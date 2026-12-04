using Marquee.Core.Formatting;
using Marquee.Core.Layout;
using Marquee.Core.Quotes;
using Marquee.Core.Rendering;

namespace Marquee.Core;

/// <summary>
/// Orquestra o marquee: recebe ticks do feed, decide o que mudou e comanda o <see cref="IMarqueeRenderer"/>.
/// </summary>
/// <remarks>
/// <para><b>Threading</b></para>
/// <list type="bullet">
///   <item><see cref="Post(string, decimal, decimal)"/> e <see cref="SetSymbols"/>: qualquer thread.</item>
///   <item>Todo o resto (<see cref="Flush"/>, <see cref="Attach"/>, <see cref="SetSpeed"/>…): UI thread.</item>
/// </list>
/// <para><b>Custo na UI thread</b></para>
/// <para>
/// Por frame: zero (o scroll é animação de compositor).
/// Por flush: drena só os ativos alterados, formata sem alocar e chama a plataforma apenas quando
/// o texto exibido mudou de fato.
/// </para>
/// </remarks>
public sealed class MarqueeEngine
{
    private readonly Lock _symbolsGate = new();
    private readonly QuoteStore _store = new();
    private readonly QuoteFormatter _formatter;

    private SymbolSet _pending;          // escrito por qualquer thread (sob _symbolsGate), lido na UI thread
    private SymbolSet? _built;           // UI thread
    private MarqueeLayout? _layout;      // UI thread
    private SlotState[] _slotStates = [];
    private QuoteUpdate[] _buffer = [];
    private IMarqueeRenderer? _renderer;
    private bool _layoutInvalid = true;
    private double _viewportWidth;
    private double _speed;
    private double _baseSpeed;
    private bool _running = true;

    /// <summary>Cria o engine.</summary>
    public MarqueeEngine(MarqueeOptions? options = null)
    {
        Options = options ?? new MarqueeOptions();
        Options.Validate();
        _formatter = new QuoteFormatter(Options.Culture, Options.ChangeDecimals);
        _speed = Options.PixelsPerSecond;
        _pending = new SymbolSet([], _store.Generation);
    }

    /// <summary>Configuração em uso.</summary>
    public MarqueeOptions Options { get; }

    /// <summary>Layout atualmente renderizado (null antes do primeiro flush com renderer).</summary>
    public MarqueeLayout? CurrentLayout => _layout;

    /// <summary>Renderer conectado.</summary>
    public IMarqueeRenderer? Renderer => _renderer;

    /// <summary>Velocidade atual em pixels por segundo.</summary>
    public double PixelsPerSecond => _speed;

    /// <summary>Se o scroll está rodando.</summary>
    public bool IsRunning => _running;

    // ───────────────────────── Feed (qualquer thread) ─────────────────────────

    /// <summary>
    /// Define os ativos exibidos. Thread-safe. A faixa é reconstruída no próximo <see cref="Flush"/>.
    /// </summary>
    public void SetSymbols(IReadOnlyList<MarqueeSymbol> symbols)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        MarqueeSymbol[] copy = [.. symbols];

        // O lock garante que _pending sempre corresponda à última geração do store,
        // mesmo com chamadas concorrentes.
        lock (_symbolsGate)
        {
            int generation = _store.Reset(copy);
            Volatile.Write(ref _pending, new SymbolSet(copy, generation));
        }
    }

    /// <summary>Registra um tick. Thread-safe, sem alocação. Retorna false se o ativo não está no marquee.</summary>
    /// <param name="symbol">Código do ativo.</param>
    /// <param name="last">Último preço.</param>
    /// <param name="reference">Preço de referência da variação (normalmente o fechamento anterior).</param>
    public bool Post(string symbol, decimal last, decimal reference) => _store.Post(symbol, last, reference);

    /// <summary>Igual a <see cref="Post(string, decimal, decimal)"/>, aceitando o símbolo como span (sem criar string).</summary>
    public bool Post(ReadOnlySpan<char> symbol, decimal last, decimal reference) => _store.Post(symbol, last, reference);

    // ───────────────────────── UI thread ─────────────────────────

    /// <summary>Conecta um renderer. A faixa é reconstruída no próximo flush.</summary>
    public void Attach(IMarqueeRenderer renderer)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        if (!ReferenceEquals(_renderer, renderer)) _renderer?.Clear();
        _renderer = renderer;
        InvalidateLayout();
    }

    /// <summary>Desconecta o renderer atual (ex.: view saiu da tela). Ticks continuam sendo acumulados.</summary>
    public void Detach()
    {
        _renderer?.Clear();
        _renderer = null;
        _built = null;
        _layout = null;
        _layoutInvalid = true;
    }

    /// <summary>Força reconstrução no próximo flush (mudança de fonte, altura, reanexação à janela…).</summary>
    public void InvalidateLayout() => _layoutInvalid = true;

    /// <summary>Informa a largura visível. Só reconstrói se o número de cópias necessárias mudar.</summary>
    public void SetViewportWidth(double width)
    {
        if (double.IsNaN(width) || width < 0) width = 0;
        _viewportWidth = width;

        if (_layout is not null &&
            MarqueeLayoutCalculator.RequiredCopies(_layout.LoopWidth, width) != _layout.Copies)
        {
            _layoutInvalid = true;
        }
    }

    /// <summary>Altera a velocidade sem reiniciar o loop.</summary>
    public void SetSpeed(double pixelsPerSecond)
    {
        if (!(pixelsPerSecond > 0) || double.IsInfinity(pixelsPerSecond))
            throw new ArgumentOutOfRangeException(nameof(pixelsPerSecond), pixelsPerSecond, "Use um valor positivo.");

        _speed = pixelsPerSecond;
        ApplyRate();
    }

    /// <summary>Pausa ou retoma o scroll, preservando a posição.</summary>
    public void SetRunning(bool running)
    {
        _running = running;
        ApplyRate();
    }

    /// <summary>
    /// Aplica as cotações acumuladas desde o último flush. Chamar na UI thread, na cadência de
    /// <see cref="MarqueeOptions.FlushInterval"/>.
    /// </summary>
    public void Flush()
    {
        var renderer = _renderer;
        if (renderer is null) return;

        if (_layoutInvalid || !ReferenceEquals(Volatile.Read(ref _pending), _built))
        {
            Rebuild(renderer);
            return;
        }

        int count = _store.Drain(_buffer, out int generation);
        if (generation != _built!.Generation)
        {
            // Conjunto de ativos trocou entre o check acima e o drain: os índices não batem com o layout.
            // O próximo flush reconstrói a partir do snapshot completo, então nada se perde.
            _layoutInvalid = true;
            return;
        }

        for (int i = 0; i < count; i++)
        {
            Apply(renderer, in _buffer[i], flash: true);
        }
    }

    private void Rebuild(IMarqueeRenderer renderer)
    {
        var set = Volatile.Read(ref _pending);
        _layoutInvalid = false;

        var layout = MarqueeLayoutCalculator.Compute(set.Symbols, Options, _formatter, renderer.Measurer, _viewportWidth);
        _layout = layout;
        _built = set;

        int n = set.Symbols.Length;
        _slotStates = new SlotState[n];
        for (int i = 0; i < n; i++) _slotStates[i] = new SlotState(Options.EmptyPriceText, Options.EmptyChangeText);
        if (_buffer.Length < n) _buffer = new QuoteUpdate[n];

        var names = new string[n];
        for (int i = 0; i < n; i++) names[i] = set.Symbols[i].Symbol;

        renderer.Build(layout, names, Options.EmptyPriceText, Options.EmptyChangeText);

        int count = _store.Snapshot(_buffer, out int generation);
        if (generation == set.Generation)
        {
            for (int i = 0; i < count; i++) Apply(renderer, in _buffer[i], flash: false);
        }
        else
        {
            _layoutInvalid = true; // conjunto mudou durante o rebuild; refaz no próximo flush
        }

        _baseSpeed = _speed;
        if (layout.Copies > 0)
        {
            renderer.StartLoop(layout.LoopWidth, TimeSpan.FromSeconds(layout.LoopWidth / _baseSpeed));
            renderer.SetPlaybackRate(_running ? 1d : 0d);
        }
    }

    private void Apply(IMarqueeRenderer renderer, in QuoteUpdate update, bool flash)
    {
        var symbol = _built!.Symbols[update.Slot];
        var geometry = _layout!.Slots[update.Slot];
        var state = _slotStates[update.Slot];
        Span<char> scratch = stackalloc char[64];

        int priceLength = _formatter.FormatPrice(update.Last, symbol.PriceDecimals, scratch);
        if (priceLength < 0) return; // não cabe nem no scratch: valor absurdo, ignora
        if (priceLength > geometry.PriceCapacity) _layoutInvalid = true;
        bool priceChanged = state.Price.TryUpdate(scratch[..priceLength]);

        decimal percent = QuoteFormatter.ChangePercent(update.Last, update.Reference);
        int changeLength = _formatter.FormatChange(percent, scratch);
        if (changeLength < 0) return;
        if (changeLength > geometry.ChangeCapacity) _layoutInvalid = true;
        bool changeChanged = state.Change.TryUpdate(scratch[..changeLength]);

        var dayDirection = _formatter.DirectionOf(percent);
        bool directionChanged = dayDirection != state.DayDirection;
        state.DayDirection = dayDirection;

        if (priceChanged || changeChanged || directionChanged)
        {
            renderer.SetSlot(update.Slot, state.Price.Value, state.Change.Value, dayDirection);
        }

        if (flash && state.HasDisplayed && update.Last != state.DisplayedLast)
        {
            renderer.Flash(update.Slot, update.Last > state.DisplayedLast ? PriceDirection.Up : PriceDirection.Down);
        }

        state.DisplayedLast = update.Last;
        state.HasDisplayed = true;
    }

    private void ApplyRate()
    {
        if (_renderer is null || _layout is null || _layout.Copies == 0 || _layoutInvalid) return;
        _renderer.SetPlaybackRate(_running ? _speed / _baseSpeed : 0d);
    }

    private sealed record SymbolSet(MarqueeSymbol[] Symbols, int Generation);

    private sealed class SlotState(string emptyPrice, string emptyChange)
    {
        public TextCache Price { get; } = Init(emptyPrice);
        public TextCache Change { get; } = Init(emptyChange);
        public PriceDirection DayDirection { get; set; }
        public decimal DisplayedLast { get; set; }
        public bool HasDisplayed { get; set; }

        private static TextCache Init(string text)
        {
            var cache = new TextCache();
            cache.Set(text);
            return cache;
        }
    }
}

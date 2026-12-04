using System.Globalization;
using Microsoft.Maui.Handlers;

#if WINDOWS
using PlatformView = Microsoft.UI.Xaml.Controls.Canvas;
#elif MACCATALYST
using PlatformView = UIKit.UIView;
#endif

namespace Marquee;

/// <summary>
/// Parte compartilhada: layout, timer de refresh e detecção de mudança.
/// Cada plataforma implementa só o desenho (Platforms/*): medir texto, criar os textos,
/// trocar um texto e animar a faixa no compositor.
/// </summary>
/// <remarks>
/// Regras de performance:
/// <list type="number">
///   <item>O scroll é uma animação de compositor iniciada uma vez; a UI thread não participa dos frames.</item>
///   <item>Cada campo tem largura fixa (pior caso medido): trocar um preço nunca reorganiza a faixa.</item>
///   <item>O texto só é enviado à plataforma quando o valor exibido muda.</item>
///   <item>Timer e elementos nativos só existem enquanto a view está carregada.</item>
/// </list>
/// </remarks>
public partial class MarqueeHandler : ViewHandler<MarqueeView, PlatformView>
{
    public static readonly IPropertyMapper<MarqueeView, MarqueeHandler> Mapper =
        new PropertyMapper<MarqueeView, MarqueeHandler>(ViewMapper)
        {
            [nameof(MarqueeView.Symbols)] = (h, _) => h.Rebuild(),
            [nameof(MarqueeView.PriceFormat)] = (h, _) => h.Rebuild(),
            [nameof(MarqueeView.PixelsPerSecond)] = (h, _) => h.Rebuild(),
            [nameof(MarqueeView.RefreshInterval)] = (h, v) => { if (h._timer is not null) h._timer.Interval = v.RefreshInterval; },
            [nameof(MarqueeView.QuoteProvider)] = (h, _) => h.Refresh(),
        };

    private const double FieldGap = 6;
    private const double SlotGap = 24;
    private const string EmptyText = "—";
    private const string ChangeFormat = "+0.00;-0.00;0.00"; // a 3ª seção evita "+0,00" / "-0,00"
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("pt-BR");

    private IDispatcherTimer? _timer;
    private bool _loaded;
    private string[] _symbols = [];
    private string?[] _shownPrice = [];
    private string?[] _shownChange = [];
    private int[] _shownDirection = [];
    private double _loopWidth;
    private int _copies;
    private double _width;
    private double _height;

    public MarqueeHandler() : base(Mapper)
    {
    }

    protected override void ConnectHandler(PlatformView platformView)
    {
        base.ConnectHandler(platformView);
        VirtualView.Loaded += OnLoaded;
        VirtualView.Unloaded += OnUnloaded;
        VirtualView.SizeChanged += OnSizeChanged;
        ConnectPlatform();
        if (VirtualView.IsLoaded) OnLoaded(null, EventArgs.Empty);
    }

    protected override void DisconnectHandler(PlatformView platformView)
    {
        VirtualView.Loaded -= OnLoaded;
        VirtualView.Unloaded -= OnUnloaded;
        VirtualView.SizeChanged -= OnSizeChanged;
        OnUnloaded(null, EventArgs.Empty);
        DisconnectPlatform();
        base.DisconnectHandler(platformView);
    }

    private void OnLoaded(object? sender, EventArgs e)
    {
        _loaded = true;
        if (VirtualView.Width >= 0 && VirtualView.Height >= 0)
        {
            _width = VirtualView.Width;
            _height = VirtualView.Height;
            UpdateClip(_width, _height);
        }

        _timer ??= CreateTimer();
        _timer.Interval = VirtualView.RefreshInterval;
        _timer.Start();
        Rebuild();
    }

    private void OnUnloaded(object? sender, EventArgs e)
    {
        _loaded = false;
        _timer?.Stop();
        StopLoop();
        ClearSlots();
    }

    private void OnSizeChanged(object? sender, EventArgs e)
    {
        double width = VirtualView.Width, height = VirtualView.Height;
        if (width < 0 || height < 0) return;
        UpdateClip(width, height);

        bool heightChanged = height != _height;
        _width = width;
        _height = height;

        // Redimensionar a janela não reconstrói nada, a menos que a altura mude
        // ou a faixa deixe de cobrir a largura visível.
        if (heightChanged || RequiredCopies() > _copies) Rebuild();
    }

    private IDispatcherTimer CreateTimer()
    {
        var timer = VirtualView.Dispatcher.CreateTimer();
        timer.IsRepeating = true;
        timer.Tick += (_, _) => Refresh();
        return timer;
    }

    /// <summary>Mede, recria os textos e reinicia o loop. Só roda quando ativos, formato, velocidade ou altura mudam.</summary>
    private void Rebuild()
    {
        if (!_loaded || VirtualView is null) return;

        StopLoop();
        _symbols = [.. VirtualView.Symbols ?? []];
        int count = _symbols.Length;
        _shownPrice = new string?[count];
        _shownChange = new string?[count];
        _shownDirection = new int[count];

        if (count == 0 || _height <= 0)
        {
            ClearSlots();
            _loopWidth = 0;
            _copies = 0;
            return;
        }

        // Largura do pior caso (dígito 8 é dos mais largos), medida uma vez para todos os ativos.
        double priceWidth = Math.Ceiling(Measure(888_888.888888m.ToString(VirtualView.PriceFormat, Culture), bold: false));
        double changeWidth = Math.Ceiling(Measure((-888.88m).ToString(ChangeFormat, Culture) + "%", bold: false));

        var slotX = new double[count];
        var symbolWidth = new double[count];
        double x = 0;
        for (int i = 0; i < count; i++)
        {
            slotX[i] = x;
            symbolWidth[i] = Math.Ceiling(Measure(_symbols[i], bold: true));
            x += symbolWidth[i] + FieldGap + priceWidth + FieldGap + changeWidth + SlotGap;
        }

        _loopWidth = x;
        _copies = RequiredCopies();

        BuildSlots(slotX, symbolWidth, priceWidth, changeWidth);
        Refresh();
        StartLoop(_loopWidth, TimeSpan.FromSeconds(_loopWidth / VirtualView.PixelsPerSecond));
    }

    /// <summary>Lê o cache e atualiza só o que mudou na tela. Roda a cada <see cref="MarqueeView.RefreshInterval"/>.</summary>
    private void Refresh()
    {
        var provider = VirtualView?.QuoteProvider;
        if (!_loaded || provider is null || _copies == 0) return;

        string format = VirtualView!.PriceFormat;
        for (int i = 0; i < _symbols.Length; i++)
        {
            if (provider(_symbols[i]) is not { } quote) continue;

            string price = quote.Last.ToString(format, Culture);
            string change = quote.ChangePercent.ToString(ChangeFormat, Culture) + "%";
            int direction = Math.Sign(Math.Round(quote.ChangePercent, 2, MidpointRounding.AwayFromZero));

            if (price == _shownPrice[i] && change == _shownChange[i] && direction == _shownDirection[i]) continue;

            _shownPrice[i] = price;
            _shownChange[i] = change;
            _shownDirection[i] = direction;
            SetSlotText(i, price, change, direction);
        }
    }

    /// <summary>Cópias da lista lado a lado para o viewport ficar sempre coberto durante o ciclo.</summary>
    private int RequiredCopies() =>
        _loopWidth <= 0 ? 0 : Math.Max(2, 1 + (int)Math.Ceiling(_width / _loopWidth));

    // ───── Implementado por plataforma (Platforms/Windows, Platforms/MacCatalyst) ─────

    /// <summary>Largura do texto com a fonte real.</summary>
    private partial double Measure(string text, bool bold);

    /// <summary>Recria os textos: <c>_copies</c> cópias de cada ativo, deslocadas de <c>_loopWidth</c>.</summary>
    private partial void BuildSlots(double[] slotX, double[] symbolWidth, double priceWidth, double changeWidth);

    /// <summary>Troca preço/variação/cor de um ativo em todas as cópias.</summary>
    private partial void SetSlotText(int index, string price, string change, int direction);

    /// <summary>Translação linear infinita de 0 a -loopWidth, executada pelo compositor.</summary>
    private partial void StartLoop(double loopWidth, TimeSpan period);

    private partial void StopLoop();

    private partial void ClearSlots();

    partial void ConnectPlatform();

    partial void DisconnectPlatform();

    partial void UpdateClip(double width, double height);
}

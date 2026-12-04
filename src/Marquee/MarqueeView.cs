namespace Marquee;

/// <summary>Cotação que o marquee exibe. Vem do cache de preços do app.</summary>
public readonly record struct MarqueeQuote(decimal Last, decimal ChangePercent);

/// <summary>
/// Ticker de ativos. O scroll roda no compositor do SO (fora da UI thread);
/// a UI thread só troca o texto dos ativos cujo valor exibido mudou, a cada <see cref="RefreshInterval"/>.
/// </summary>
public class MarqueeView : View
{
    public static readonly BindableProperty SymbolsProperty =
        BindableProperty.Create(nameof(Symbols), typeof(IReadOnlyList<string>), typeof(MarqueeView), Array.Empty<string>());

    public static readonly BindableProperty QuoteProviderProperty =
        BindableProperty.Create(nameof(QuoteProvider), typeof(Func<string, MarqueeQuote?>), typeof(MarqueeView));

    public static readonly BindableProperty PixelsPerSecondProperty =
        BindableProperty.Create(nameof(PixelsPerSecond), typeof(double), typeof(MarqueeView), 60d,
            validateValue: (_, v) => v is double d && d > 0 && !double.IsInfinity(d));

    public static readonly BindableProperty RefreshIntervalProperty =
        BindableProperty.Create(nameof(RefreshInterval), typeof(TimeSpan), typeof(MarqueeView), TimeSpan.FromMilliseconds(500));

    public static readonly BindableProperty PriceFormatProperty =
        BindableProperty.Create(nameof(PriceFormat), typeof(string), typeof(MarqueeView), "N2");

    public MarqueeView() => HeightRequest = 28;

    /// <summary>Ativos exibidos, na ordem. Alterar reconstrói a faixa.</summary>
    public IReadOnlyList<string> Symbols
    {
        get => (IReadOnlyList<string>)GetValue(SymbolsProperty);
        set => SetValue(SymbolsProperty, value);
    }

    /// <summary>
    /// Leitura do cache de preços: chamada na UI thread, uma vez por ativo a cada refresh.
    /// Deve ser uma consulta barata e sem bloqueio. Retorne null se ainda não houver cotação.
    /// </summary>
    public Func<string, MarqueeQuote?>? QuoteProvider
    {
        get => (Func<string, MarqueeQuote?>?)GetValue(QuoteProviderProperty);
        set => SetValue(QuoteProviderProperty, value);
    }

    /// <summary>Velocidade do scroll.</summary>
    public double PixelsPerSecond
    {
        get => (double)GetValue(PixelsPerSecondProperty);
        set => SetValue(PixelsPerSecondProperty, value);
    }

    /// <summary>Intervalo de leitura do cache. Não afeta a fluidez do scroll.</summary>
    public TimeSpan RefreshInterval
    {
        get => (TimeSpan)GetValue(RefreshIntervalProperty);
        set => SetValue(RefreshIntervalProperty, value);
    }

    /// <summary>Formato .NET do preço (ex.: "N2", "N0").</summary>
    public string PriceFormat
    {
        get => (string)GetValue(PriceFormatProperty);
        set => SetValue(PriceFormatProperty, value);
    }
}

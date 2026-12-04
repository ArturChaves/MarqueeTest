using System.Globalization;

namespace Marquee.Core.Formatting;

/// <summary>
/// Formata preço e variação direto em <see cref="Span{T}"/>, sem alocar.
/// </summary>
public sealed class QuoteFormatter
{
    private static readonly string[] PriceFormats =
        [.. Enumerable.Range(0, QuoteFormatterLimits.MaxDecimals + 1).Select(d => "N" + d.ToString(CultureInfo.InvariantCulture))];

    private readonly NumberFormatInfo _numberFormat;
    private readonly string _changeFormat;
    private readonly string _percentSymbol;

    /// <param name="culture">Cultura de formatação (separadores, símbolo de %).</param>
    /// <param name="changeDecimals">Casas decimais da variação percentual.</param>
    public QuoteFormatter(CultureInfo culture, int changeDecimals)
    {
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentOutOfRangeException.ThrowIfNegative(changeDecimals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(changeDecimals, QuoteFormatterLimits.MaxDecimals);

        _numberFormat = culture.NumberFormat;
        ChangeDecimals = changeDecimals;
        _percentSymbol = _numberFormat.PercentSymbol;

        // "+" é literal em formatos customizados. A 3ª seção cobre valores que arredondam para zero,
        // evitando "+0,00%" / "-0,00%".
        string fraction = changeDecimals == 0 ? string.Empty : "." + new string('0', changeDecimals);
        _changeFormat = $"+#,##0{fraction};-#,##0{fraction};0{fraction}";
    }

    /// <summary>Casas decimais da variação.</summary>
    public int ChangeDecimals { get; }

    /// <summary>Formata o preço. Retorna o número de caracteres escritos ou -1 se não couber.</summary>
    public int FormatPrice(decimal price, int decimals, Span<char> destination)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(decimals);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(decimals, QuoteFormatterLimits.MaxDecimals);
        return price.TryFormat(destination, out int written, PriceFormats[decimals], _numberFormat) ? written : -1;
    }

    /// <summary>Formata a variação percentual (ex.: "+1,25%"). Retorna caracteres escritos ou -1.</summary>
    public int FormatChange(decimal percent, Span<char> destination)
    {
        if (!percent.TryFormat(destination, out int written, _changeFormat, _numberFormat)) return -1;
        if (!_percentSymbol.AsSpan().TryCopyTo(destination[written..])) return -1;
        return written + _percentSymbol.Length;
    }

    /// <summary>Variação percentual de <paramref name="last"/> sobre <paramref name="reference"/>.</summary>
    public static decimal ChangePercent(decimal last, decimal reference) =>
        reference == 0m ? 0m : (last - reference) / reference * 100m;

    /// <summary>Sentido da variação considerando o arredondamento exibido (evita verde em "0,00%").</summary>
    public PriceDirection DirectionOf(decimal percent) =>
        Math.Round(percent, ChangeDecimals, MidpointRounding.AwayFromZero) switch
        {
            > 0m => PriceDirection.Up,
            < 0m => PriceDirection.Down,
            _ => PriceDirection.Unchanged,
        };
}

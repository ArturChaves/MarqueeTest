namespace Marquee.Core;

/// <summary>
/// Ativo exibido no marquee.
/// </summary>
/// <param name="Symbol">Código do ativo (ex.: PETR4, WINZ26).</param>
/// <param name="PriceDecimals">Casas decimais do preço (0–8). Ex.: 2 para ações, 0 para mini-índice.</param>
public sealed record MarqueeSymbol(string Symbol, int PriceDecimals = 2)
{
    /// <summary>Código do ativo.</summary>
    public string Symbol { get; } = !string.IsNullOrWhiteSpace(Symbol)
        ? Symbol
        : throw new ArgumentException("O símbolo não pode ser vazio.", nameof(Symbol));

    /// <summary>Casas decimais do preço.</summary>
    public int PriceDecimals { get; } = PriceDecimals is >= 0 and <= QuoteFormatterLimits.MaxDecimals
        ? PriceDecimals
        : throw new ArgumentOutOfRangeException(nameof(PriceDecimals), PriceDecimals, "Use de 0 a 8 casas decimais.");
}

internal static class QuoteFormatterLimits
{
    public const int MaxDecimals = 8;
}

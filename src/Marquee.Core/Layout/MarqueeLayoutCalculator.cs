using System.Globalization;
using Marquee.Core.Formatting;
using Marquee.Core.Rendering;

namespace Marquee.Core.Layout;

/// <summary>
/// Calcula larguras fixas por slot a partir do pior caso de dígitos.
/// </summary>
/// <remarks>
/// Largura fixa é o que garante que uma mudança de preço (ex.: 9,99 → 10,01) nunca reflua a faixa:
/// a troca de texto fica confinada ao próprio campo e o loop não "pula".
/// O template usa o dígito 8 (dos mais largos em fontes proporcionais); com dígitos tabulares
/// todos têm a mesma largura.
/// </remarks>
public static class MarqueeLayoutCalculator
{
    private const int ScratchSize = 64;

    /// <summary>Calcula o layout completo.</summary>
    public static MarqueeLayout Compute(
        IReadOnlyList<MarqueeSymbol> symbols,
        MarqueeOptions options,
        QuoteFormatter formatter,
        ITextMeasurer measurer,
        double viewportWidth)
    {
        ArgumentNullException.ThrowIfNull(symbols);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(formatter);
        ArgumentNullException.ThrowIfNull(measurer);

        Span<char> scratch = stackalloc char[ScratchSize];

        // Variação: um único template para todos os slots (sinal + dígitos + decimais + %).
        int changeChars = formatter.FormatChange(-Eights(options.MaxChangeIntegerDigits, formatter.ChangeDecimals), scratch);
        string changeTemplate = new(scratch[..changeChars]);
        double changeWidth = Math.Ceiling(Math.Max(
            measurer.Measure(changeTemplate, TextRole.Change),
            measurer.Measure(options.EmptyChangeText, TextRole.Change)));

        // Preço: um template por quantidade de casas decimais.
        var priceByDecimals = new Dictionary<int, (double Width, int Chars)>();

        var slots = new SlotGeometry[symbols.Count];
        double x = 0;
        for (int i = 0; i < symbols.Count; i++)
        {
            var symbol = symbols[i];

            if (!priceByDecimals.TryGetValue(symbol.PriceDecimals, out var price))
            {
                int chars = formatter.FormatPrice(Eights(options.MaxPriceIntegerDigits, symbol.PriceDecimals), symbol.PriceDecimals, scratch);
                string template = new(scratch[..chars]);
                double width = Math.Ceiling(Math.Max(
                    measurer.Measure(template, TextRole.Price),
                    measurer.Measure(options.EmptyPriceText, TextRole.Price)));
                price = (width, chars);
                priceByDecimals[symbol.PriceDecimals] = price;
            }

            double symbolWidth = Math.Ceiling(measurer.Measure(symbol.Symbol, TextRole.Symbol));
            double priceX = symbolWidth + options.FieldSpacing;
            double changeX = priceX + price.Width + options.FieldSpacing;
            double slotWidth = changeX + changeWidth + options.SlotSpacing;

            slots[i] = new SlotGeometry(x, symbolWidth, priceX, price.Width, changeX, changeWidth, slotWidth, price.Chars, changeChars);
            x += slotWidth;
        }

        return new MarqueeLayout(slots, x, RequiredCopies(x, viewportWidth), viewportWidth);
    }

    /// <summary>
    /// Cópias necessárias para que, em qualquer ponto do ciclo, o viewport esteja coberto.
    /// Com a faixa transladando de 0 a -loop, precisamos de loop * cópias ≥ loop + viewport.
    /// </summary>
    public static int RequiredCopies(double loopWidth, double viewportWidth)
    {
        if (loopWidth <= 0) return 0;
        double viewport = Math.Max(0, viewportWidth);
        return Math.Max(2, 1 + (int)Math.Ceiling(viewport / loopWidth));
    }

    private static decimal Eights(int integerDigits, int decimals)
    {
        string text = decimals == 0
            ? new string('8', integerDigits)
            : new string('8', integerDigits) + "." + new string('8', decimals);
        return decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
    }
}

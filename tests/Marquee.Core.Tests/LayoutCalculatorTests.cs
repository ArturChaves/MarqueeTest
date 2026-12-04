using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Marquee.Core.Formatting;
using Marquee.Core.Layout;

namespace Marquee.Core.Tests;

[TestClass]
public sealed class LayoutCalculatorTests
{
    private static readonly MarqueeOptions Options = new()
    {
        FieldSpacing = 5,
        SlotSpacing = 20,
        MaxPriceIntegerDigits = 3,
        MaxChangeIntegerDigits = 2,
    };

    private static readonly QuoteFormatter Formatter = new(CultureInfo.GetCultureInfo("pt-BR"), 2);

    [TestMethod]
    public void Compute_ReservesWorstCaseWidths()
    {
        var layout = MarqueeLayoutCalculator.Compute(
            [new MarqueeSymbol("PETR4", 2)], Options, Formatter, new FixedWidthMeasurer(), viewportWidth: 0);

        var slot = layout.Slots[0];
        // "PETR4" = 5 chars; preço "888,88" = 6; variação "-88,88%" = 7
        Assert.AreEqual(50, slot.SymbolWidth);
        Assert.AreEqual(55, slot.PriceX);
        Assert.AreEqual(60, slot.PriceWidth);
        Assert.AreEqual(120, slot.ChangeX);
        Assert.AreEqual(70, slot.ChangeWidth);
        Assert.AreEqual(210, slot.Width);
        Assert.AreEqual(6, slot.PriceCapacity);
        Assert.AreEqual(7, slot.ChangeCapacity);
    }

    [TestMethod]
    public void Compute_SlotsAreContiguousAndLoopIsSum()
    {
        var layout = MarqueeLayoutCalculator.Compute(
            [new MarqueeSymbol("A"), new MarqueeSymbol("BBBB", 0)], Options, Formatter, new FixedWidthMeasurer(), 0);

        Assert.AreEqual(0, layout.Slots[0].X);
        Assert.AreEqual(layout.Slots[0].Width, layout.Slots[1].X);
        Assert.AreEqual(layout.Slots[0].Width + layout.Slots[1].Width, layout.LoopWidth);
    }

    [TestMethod]
    public void Compute_MeasuresPriceTemplateOncePerDecimals()
    {
        var measurer = new FixedWidthMeasurer();
        MarqueeLayoutCalculator.Compute(
            [.. Enumerable.Range(0, 50).Select(i => new MarqueeSymbol($"S{i}"))], Options, Formatter, measurer, 0);

        // 2 (variação + vazio) + 2 (template de preço + vazio, uma vez) + 50 símbolos
        Assert.AreEqual(54, measurer.Calls);
    }

    [TestMethod]
    [DataRow(1000, 0, 2)]
    [DataRow(1000, 999, 2)]
    [DataRow(1000, 1000, 2)]
    [DataRow(1000, 1001, 3)]
    [DataRow(300, 1920, 8)]
    [DataRow(0, 1920, 0)]
    public void RequiredCopies_CoversViewportDuringWholeCycle(double loop, double viewport, int expected) =>
        Assert.AreEqual(expected, MarqueeLayoutCalculator.RequiredCopies(loop, viewport));

    [TestMethod]
    public void Compute_EmptyList_HasNoCopies()
    {
        var layout = MarqueeLayoutCalculator.Compute([], Options, Formatter, new FixedWidthMeasurer(), 1920);
        Assert.AreEqual(0, layout.Copies);
        Assert.AreEqual(0, layout.LoopWidth);
    }
}

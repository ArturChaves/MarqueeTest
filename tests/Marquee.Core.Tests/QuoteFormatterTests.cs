using System.Globalization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Marquee.Core.Formatting;

namespace Marquee.Core.Tests;

[TestClass]
public sealed class QuoteFormatterTests
{
    private static readonly QuoteFormatter PtBr = new(CultureInfo.GetCultureInfo("pt-BR"), 2);

    private static string Price(decimal value, int decimals)
    {
        Span<char> buffer = stackalloc char[64];
        return new string(buffer[..PtBr.FormatPrice(value, decimals, buffer)]);
    }

    private static string Change(decimal value)
    {
        Span<char> buffer = stackalloc char[64];
        return new string(buffer[..PtBr.FormatChange(value, buffer)]);
    }

    [TestMethod]
    [DataRow("38.42", 2, "38,42")]
    [DataRow("1234.5", 2, "1.234,50")]
    [DataRow("128450", 0, "128.450")]
    [DataRow("5.1234", 4, "5,1234")]
    public void FormatPrice_UsesCultureSeparators(string value, int decimals, string expected) =>
        Assert.AreEqual(expected, Price(decimal.Parse(value, CultureInfo.InvariantCulture), decimals));

    [TestMethod]
    [DataRow("1.254", "+1,25%")]
    [DataRow("-3.5", "-3,50%")]
    [DataRow("0", "0,00%")]
    [DataRow("0.001", "0,00%")]
    [DataRow("-0.001", "0,00%")]
    [DataRow("1234.5", "+1.234,50%")]
    public void FormatChange_SignAndZero(string value, string expected) =>
        Assert.AreEqual(expected, Change(decimal.Parse(value, CultureInfo.InvariantCulture)));

    [TestMethod]
    public void FormatPrice_DestinationTooSmall_ReturnsMinusOne()
    {
        Span<char> tiny = stackalloc char[2];
        Assert.AreEqual(-1, PtBr.FormatPrice(1234.56m, 2, tiny));
    }

    [TestMethod]
    public void ChangePercent_ZeroReference_IsZero() =>
        Assert.AreEqual(0m, QuoteFormatter.ChangePercent(10m, 0m));

    [TestMethod]
    public void ChangePercent_Computes() =>
        Assert.AreEqual(10m, QuoteFormatter.ChangePercent(11m, 10m));

    [TestMethod]
    [DataRow("0.004", PriceDirection.Unchanged)]
    [DataRow("0.005", PriceDirection.Up)]
    [DataRow("-0.2", PriceDirection.Down)]
    public void DirectionOf_FollowsDisplayedRounding(string value, PriceDirection expected) =>
        Assert.AreEqual(expected, PtBr.DirectionOf(decimal.Parse(value, CultureInfo.InvariantCulture)));

    [TestMethod]
    public void Format_DoesNotAllocate()
    {
        Span<char> buffer = stackalloc char[64];
        PtBr.FormatPrice(1m, 2, buffer);
        PtBr.FormatChange(1m, buffer);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            PtBr.FormatPrice(i * 1.37m, 2, buffer);
            PtBr.FormatChange(i * 0.01m, buffer);
        }

        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Marquee.Core.Quotes;

namespace Marquee.Core.Tests;

[TestClass]
public sealed class QuoteStoreTests
{
    private static QuoteStore Create(params string[] symbols)
    {
        var store = new QuoteStore();
        store.Reset([.. symbols.Select(s => new MarqueeSymbol(s))]);
        return store;
    }

    [TestMethod]
    public void Post_SameSymbolManyTimes_DrainReturnsOnlyLatest()
    {
        var store = Create("PETR4", "VALE3");
        for (int i = 1; i <= 100; i++) store.Post("PETR4", i, 50m);

        var buffer = new QuoteUpdate[10];
        int count = store.Drain(buffer, out _);

        Assert.AreEqual(1, count);
        Assert.AreEqual(new QuoteUpdate(0, 100m, 50m), buffer[0]);
    }

    [TestMethod]
    public void Post_UnknownSymbol_ReturnsFalseAndMarksNothing()
    {
        var store = Create("PETR4");
        Assert.IsFalse(store.Post("XXXX3", 1m, 1m));
        Assert.AreEqual(0, store.Drain(new QuoteUpdate[4], out _));
    }

    [TestMethod]
    public void Post_SpanOverload_FindsSymbolWithoutString()
    {
        var store = Create("PETR4");
        ReadOnlySpan<char> raw = "xxPETR4yy".AsSpan(2, 5);
        Assert.IsTrue(store.Post(raw, 10m, 9m));
        Assert.AreEqual(1, store.Drain(new QuoteUpdate[4], out _));
    }

    [TestMethod]
    public void Drain_ClearsDirtyMarks()
    {
        var store = Create("PETR4");
        store.Post("PETR4", 1m, 1m);
        var buffer = new QuoteUpdate[4];

        Assert.AreEqual(1, store.Drain(buffer, out _));
        Assert.AreEqual(0, store.Drain(buffer, out _));
    }

    [TestMethod]
    public void Drain_SmallBuffer_KeepsRemainderForNextDrain()
    {
        var symbols = Enumerable.Range(0, 130).Select(i => $"S{i}").ToArray(); // atravessa 3 palavras do bitset
        var store = Create(symbols);
        foreach (var s in symbols) store.Post(s, 1m, 1m);

        var buffer = new QuoteUpdate[50];
        var seen = new HashSet<int>();
        int total = 0, n;
        while ((n = store.Drain(buffer, out _)) > 0)
        {
            total += n;
            for (int i = 0; i < n; i++) Assert.IsTrue(seen.Add(buffer[i].Slot), "slot repetido");
        }

        Assert.AreEqual(130, total);
    }

    [TestMethod]
    public void Reset_IncrementsGenerationAndDropsPrices()
    {
        var store = Create("PETR4");
        int before = store.Generation;
        store.Post("PETR4", 1m, 1m);

        int after = store.Reset([new MarqueeSymbol("VALE3")]);

        Assert.AreEqual(before + 1, after);
        Assert.AreEqual(0, store.Snapshot(new QuoteUpdate[4], out _));
        Assert.IsFalse(store.Post("PETR4", 1m, 1m));
    }

    [TestMethod]
    public void Reset_DuplicateSymbol_Throws()
    {
        var store = new QuoteStore();
        Assert.ThrowsExactly<ArgumentException>(() => store.Reset([new MarqueeSymbol("PETR4"), new MarqueeSymbol("PETR4")]));
    }

    [TestMethod]
    public void Snapshot_ReturnsOnlySlotsWithValueAndClearsDirty()
    {
        var store = Create("A", "B", "C");
        store.Post("C", 3m, 1m);
        store.Post("A", 1m, 1m);

        var buffer = new QuoteUpdate[3];
        int count = store.Snapshot(buffer, out _);

        Assert.AreEqual(2, count);
        Assert.AreEqual(0, buffer[0].Slot);
        Assert.AreEqual(2, buffer[1].Slot);
        Assert.AreEqual(0, store.Drain(buffer, out _));
    }

    [TestMethod]
    public void ConcurrentPosts_FinalValueIsConsistent()
    {
        var symbols = Enumerable.Range(0, 64).Select(i => $"S{i}").ToArray();
        var store = Create(symbols);
        const int perThread = 20_000;

        Parallel.For(0, 8, t =>
        {
            for (int i = 0; i < perThread; i++)
            {
                // last == reference sempre: uma leitura rasgada quebraria a igualdade.
                decimal v = t * 1_000_000m + i;
                store.Post(symbols[i % symbols.Length], v, v);
            }
        });

        var buffer = new QuoteUpdate[64];
        int count = store.Drain(buffer, out _);
        Assert.AreEqual(64, count);
        for (int i = 0; i < count; i++) Assert.AreEqual(buffer[i].Last, buffer[i].Reference);
    }

    [TestMethod]
    public void PostAndDrain_SteadyState_DoNotAllocate()
    {
        var symbols = Enumerable.Range(0, 100).Select(i => $"S{i}").ToArray();
        var store = Create(symbols);
        var buffer = new QuoteUpdate[100];

        // aquecimento (JIT / tiering)
        for (int i = 0; i < 1_000; i++) store.Post(symbols[i % 100], i, 1m);
        store.Drain(buffer, out _);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 100; round++)
        {
            for (int i = 0; i < 1_000; i++) store.Post(symbols[i % 100], i, 1m);
            store.Drain(buffer, out _);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, allocated, $"Alocou {allocated} bytes em 100k posts + 100 drains.");
    }
}

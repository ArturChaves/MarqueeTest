using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Marquee.Core.Tests;

[TestClass]
public sealed class MarqueeEngineTests
{
    private static (MarqueeEngine Engine, RecordingRenderer Renderer) CreateAttached(params string[] symbols)
    {
        var engine = new MarqueeEngine(new MarqueeOptions { PixelsPerSecond = 100, MaxPriceIntegerDigits = 3 });
        engine.SetSymbols([.. symbols.Select(s => new MarqueeSymbol(s))]);
        var renderer = new RecordingRenderer();
        engine.Attach(renderer);
        engine.SetViewportWidth(500);
        engine.Flush(); // primeiro flush constrói
        renderer.ResetRecords();
        return (engine, renderer);
    }

    [TestMethod]
    public void Flush_WithoutRenderer_DoesNothing()
    {
        var engine = new MarqueeEngine();
        engine.SetSymbols([new MarqueeSymbol("PETR4")]);
        engine.Post("PETR4", 1m, 1m);
        engine.Flush(); // não lança
        Assert.IsNull(engine.CurrentLayout);
    }

    [TestMethod]
    public void FirstFlush_BuildsAndStartsLoopWithPeriodFromSpeed()
    {
        var engine = new MarqueeEngine(new MarqueeOptions { PixelsPerSecond = 100 });
        engine.SetSymbols([new MarqueeSymbol("PETR4"), new MarqueeSymbol("VALE3")]);
        var renderer = new RecordingRenderer();
        engine.Attach(renderer);

        engine.Flush();

        Assert.AreEqual(1, renderer.BuildCount);
        CollectionAssert.AreEqual(new[] { "PETR4", "VALE3" }, renderer.Symbols.ToArray());
        Assert.AreEqual(1, renderer.Loops.Count);
        double loop = renderer.LastLayout!.LoopWidth;
        Assert.AreEqual(loop, renderer.Loops[0].LoopWidth);
        Assert.AreEqual(TimeSpan.FromSeconds(loop / 100), renderer.Loops[0].Period);
        Assert.AreEqual(1d, renderer.Rates[^1]);
    }

    [TestMethod]
    public void Rebuild_AppliesValuesPostedBeforeAttach_WithoutFlash()
    {
        var engine = new MarqueeEngine();
        engine.SetSymbols([new MarqueeSymbol("PETR4")]);
        engine.Post("PETR4", 38.42m, 37.95m);

        var renderer = new RecordingRenderer();
        engine.Attach(renderer);
        engine.Flush();

        Assert.AreEqual(1, renderer.SlotUpdates.Count);
        Assert.AreEqual((0, "38,42", "+1,24%", PriceDirection.Up), renderer.SlotUpdates[0]);
        Assert.AreEqual(0, renderer.Flashes.Count);
    }

    [TestMethod]
    public void Flush_CoalescesTicksAndFlashesByTickDirection()
    {
        var (engine, renderer) = CreateAttached("PETR4", "VALE3");
        engine.Post("PETR4", 10m, 10m);
        engine.Flush();
        renderer.ResetRecords();

        engine.Post("PETR4", 11m, 10m);
        engine.Post("PETR4", 9.5m, 10m);
        engine.Flush();

        Assert.AreEqual(1, renderer.SlotUpdates.Count);
        Assert.AreEqual((0, "9,50", "-5,00%", PriceDirection.Down), renderer.SlotUpdates[0]);
        Assert.AreEqual(1, renderer.Flashes.Count);
        Assert.AreEqual((0, PriceDirection.Down), renderer.Flashes[0]);
    }

    [TestMethod]
    public void Flush_FirstQuoteForSlot_DoesNotFlash()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        engine.Post("PETR4", 10m, 9m);
        engine.Flush();

        Assert.AreEqual(1, renderer.SlotUpdates.Count);
        Assert.AreEqual(0, renderer.Flashes.Count);
    }

    [TestMethod]
    public void Flush_SameDisplayedValue_DoesNotCallPlatform()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        engine.Post("PETR4", 10m, 9m);
        engine.Flush();
        renderer.ResetRecords();

        engine.Post("PETR4", 10.0001m, 9m); // mesmo texto: "10,00" e "+11,11%"
        engine.Flush();

        Assert.AreEqual(0, renderer.SlotUpdates.Count);
    }

    [TestMethod]
    public void Flush_OnlyChangedSlotsReachRenderer()
    {
        var (engine, renderer) = CreateAttached("A", "B", "C", "D");
        engine.Post("C", 1m, 1m);
        engine.Flush();

        Assert.AreEqual(1, renderer.SlotUpdates.Count);
        Assert.AreEqual(2, renderer.SlotUpdates[0].Slot);
    }

    [TestMethod]
    public void SetSymbols_RebuildsOnNextFlush()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        engine.SetSymbols([new MarqueeSymbol("VALE3"), new MarqueeSymbol("ITUB4")]);
        engine.Flush();

        Assert.AreEqual(2, renderer.BuildCount);
        CollectionAssert.AreEqual(new[] { "VALE3", "ITUB4" }, renderer.Symbols.ToArray());
    }

    [TestMethod]
    public void PriceOverflowingReservedWidth_TriggersRelayout()
    {
        var (engine, renderer) = CreateAttached("PETR4"); // MaxPriceIntegerDigits = 3 → "888,88"
        engine.Post("PETR4", 1234.56m, 1000m);              // "1.234,56" não cabe
        engine.Flush();
        Assert.AreEqual(1, renderer.BuildCount);

        engine.Flush();
        Assert.AreEqual(2, renderer.BuildCount);
    }

    [TestMethod]
    public void SetViewportWidth_RebuildsOnlyWhenCopiesChange()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        double loop = engine.CurrentLayout!.LoopWidth;
        int copies = engine.CurrentLayout.Copies;

        engine.SetViewportWidth(500 + 1); // mesmo número de cópias
        engine.Flush();
        Assert.AreEqual(1, renderer.BuildCount);

        engine.SetViewportWidth(loop * (copies + 3));
        engine.Flush();
        Assert.AreEqual(2, renderer.BuildCount);
        Assert.IsTrue(engine.CurrentLayout!.Copies > copies);
    }

    [TestMethod]
    public void SetSpeed_ChangesRateWithoutRestartingLoop()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        engine.SetSpeed(150);

        Assert.AreEqual(0, renderer.Loops.Count);
        Assert.AreEqual(1.5d, renderer.Rates[^1], 1e-9);
    }

    [TestMethod]
    public void SetRunning_False_SetsRateZero_ThenRestores()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        engine.SetSpeed(200);
        engine.SetRunning(false);
        Assert.AreEqual(0d, renderer.Rates[^1]);

        engine.SetRunning(true);
        Assert.AreEqual(2d, renderer.Rates[^1], 1e-9);
    }

    [TestMethod]
    public void SetSpeed_Invalid_Throws()
    {
        var engine = new MarqueeEngine();
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => engine.SetSpeed(0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => engine.SetSpeed(double.NaN));
    }

    [TestMethod]
    public void Detach_ClearsRendererAndReattachRebuilds()
    {
        var (engine, renderer) = CreateAttached("PETR4");
        engine.Detach();
        Assert.AreEqual(1, renderer.ClearCount);

        engine.Post("PETR4", 5m, 5m); // feed continua sendo acumulado
        engine.Attach(renderer);
        engine.Flush();

        Assert.AreEqual(2, renderer.BuildCount);
        Assert.AreEqual("5,00", renderer.SlotUpdates[^1].Price);
    }

    [TestMethod]
    public void Flush_SteadyStateWithUnchangedText_DoesNotAllocate()
    {
        var symbols = Enumerable.Range(0, 100).Select(i => $"S{i}").ToArray();
        var (engine, renderer) = CreateAttached(symbols);
        foreach (var s in symbols) engine.Post(s, 10m, 10m);
        engine.Flush();

        // aquecimento: "10,00" / "+0,02%"
        foreach (var s in symbols) engine.Post(s, 10.002m, 10m);
        engine.Flush();
        renderer.ResetRecords();
        renderer.Flashes.Capacity = 10_000; // a lista do fake não pode crescer durante a medição

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int round = 0; round < 50; round++)
        {
            foreach (var s in symbols) engine.Post(s, 10.002m + round * 0.000001m, 10m); // texto exibido não muda
            engine.Flush();
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, allocated, $"Alocou {allocated} bytes");
        Assert.AreEqual(0, renderer.SlotUpdates.Count);
    }

    [TestMethod]
    public void ConcurrentSetSymbolsAndPosts_FlushNeverThrows()
    {
        var engine = new MarqueeEngine();
        var renderer = new RecordingRenderer();
        engine.Attach(renderer);
        var a = new[] { new MarqueeSymbol("A"), new MarqueeSymbol("B") };
        var b = Enumerable.Range(0, 40).Select(i => new MarqueeSymbol($"S{i}")).ToArray();

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        var feed = Task.Run(() =>
        {
            int i = 0;
            while (!cts.IsCancellationRequested)
            {
                engine.Post("A", i, 1m);
                engine.Post($"S{i % 40}", i, 1m);
                if (++i % 500 == 0) engine.SetSymbols(i % 1000 == 0 ? a : b);
            }
        });

        while (!feed.IsCompleted) engine.Flush();
        feed.Wait();
        engine.Flush();
        engine.Flush();

        Assert.IsNotNull(engine.CurrentLayout);
    }
}

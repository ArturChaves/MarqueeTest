using Marquee.Core.Layout;
using Marquee.Core.Rendering;

namespace Marquee.Core.Tests;

/// <summary>Medidor determinístico: 10 px por caractere.</summary>
internal sealed class FixedWidthMeasurer : ITextMeasurer
{
    public const double CharWidth = 10;
    public int Calls { get; private set; }

    public double Measure(string text, TextRole role)
    {
        Calls++;
        return text.Length * CharWidth;
    }
}

/// <summary>Renderer que só registra as chamadas.</summary>
internal sealed class RecordingRenderer : IMarqueeRenderer
{
    public FixedWidthMeasurer FixedMeasurer { get; } = new();
    public ITextMeasurer Measurer => FixedMeasurer;

    public int BuildCount { get; private set; }
    public MarqueeLayout? LastLayout { get; private set; }
    public IReadOnlyList<string> Symbols { get; private set; } = [];
    public List<(int Slot, string Price, string Change, PriceDirection Day)> SlotUpdates { get; } = [];
    public List<(int Slot, PriceDirection Tick)> Flashes { get; } = [];
    public List<(double LoopWidth, TimeSpan Period)> Loops { get; } = [];
    public List<double> Rates { get; } = [];
    public int ClearCount { get; private set; }

    public void Build(MarqueeLayout layout, IReadOnlyList<string> symbols, string emptyPrice, string emptyChange)
    {
        BuildCount++;
        LastLayout = layout;
        Symbols = symbols;
    }

    public void SetSlot(int slot, string price, string change, PriceDirection dayDirection) =>
        SlotUpdates.Add((slot, price, change, dayDirection));

    public void Flash(int slot, PriceDirection tickDirection) => Flashes.Add((slot, tickDirection));

    public void StartLoop(double loopWidth, TimeSpan period) => Loops.Add((loopWidth, period));

    public void SetPlaybackRate(double rate) => Rates.Add(rate);

    public void Clear() => ClearCount++;

    public void ResetRecords()
    {
        SlotUpdates.Clear();
        Flashes.Clear();
        Loops.Clear();
        Rates.Clear();
    }
}

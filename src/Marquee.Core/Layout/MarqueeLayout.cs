namespace Marquee.Core.Layout;

/// <summary>Resultado imutável do cálculo de layout.</summary>
public sealed class MarqueeLayout
{
    internal MarqueeLayout(SlotGeometry[] slots, double loopWidth, int copies, double viewportWidth)
    {
        Slots = slots;
        LoopWidth = loopWidth;
        Copies = copies;
        ViewportWidth = viewportWidth;
    }

    /// <summary>Geometria de cada slot, na ordem dos ativos.</summary>
    public IReadOnlyList<SlotGeometry> Slots { get; }

    /// <summary>Largura de uma cópia completa da lista (distância percorrida por ciclo).</summary>
    public double LoopWidth { get; }

    /// <summary>Quantas cópias da lista são renderizadas lado a lado para cobrir o viewport durante o scroll.</summary>
    public int Copies { get; }

    /// <summary>Largura do viewport usada no cálculo.</summary>
    public double ViewportWidth { get; }

    /// <summary>Largura total da faixa renderizada.</summary>
    public double StripWidth => LoopWidth * Copies;
}

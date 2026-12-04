using Marquee.Core.Layout;

namespace Marquee.Core.Rendering;

/// <summary>
/// Contrato que cada plataforma implementa. O renderer é "burro": desenha e anima o que o
/// <see cref="MarqueeEngine"/> mandar. Toda decisão (o que mudou, quando reconstruir, velocidade) é do engine.
/// </summary>
/// <remarks>
/// Todos os métodos são chamados na UI thread.
/// Requisito central: o scroll deve ser uma animação de compositor (fora da UI thread),
/// para que travadas da UI thread não afetem a fluidez.
/// </remarks>
public interface IMarqueeRenderer
{
    /// <summary>Mede texto com as fontes reais da plataforma. Usado só ao calcular layout.</summary>
    ITextMeasurer Measurer { get; }

    /// <summary>
    /// Recria todos os elementos visuais. Cada slot aparece <see cref="MarqueeLayout.Copies"/> vezes,
    /// deslocado de <see cref="MarqueeLayout.LoopWidth"/> por cópia, para o loop ser contínuo.
    /// </summary>
    void Build(MarqueeLayout layout, IReadOnlyList<string> symbols, string emptyPrice, string emptyChange);

    /// <summary>Atualiza preço, variação e cor do dia de um slot (em todas as cópias).</summary>
    void SetSlot(int slot, string price, string change, PriceDirection dayDirection);

    /// <summary>Dispara o destaque curto de mudança de preço. Deve ser animação de compositor.</summary>
    void Flash(int slot, PriceDirection tickDirection);

    /// <summary>
    /// Inicia o loop infinito: translação de 0 até -<paramref name="loopWidth"/> em <paramref name="period"/>, linear.
    /// </summary>
    void StartLoop(double loopWidth, TimeSpan period);

    /// <summary>
    /// Ajusta a velocidade sem reiniciar o loop (1 = período original, 0 = pausado).
    /// Deve preservar a posição atual.
    /// </summary>
    void SetPlaybackRate(double rate);

    /// <summary>Para a animação e remove os elementos.</summary>
    void Clear();
}

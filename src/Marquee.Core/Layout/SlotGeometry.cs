namespace Marquee.Core.Layout;

/// <summary>
/// Geometria fixa de um slot. As posições dos campos são relativas a <see cref="X"/>.
/// </summary>
/// <param name="X">Posição do slot dentro de uma cópia da faixa.</param>
/// <param name="SymbolWidth">Largura do código do ativo (começa em 0).</param>
/// <param name="PriceX">Início do preço.</param>
/// <param name="PriceWidth">Largura reservada para o preço (pior caso).</param>
/// <param name="ChangeX">Início da variação.</param>
/// <param name="ChangeWidth">Largura reservada para a variação (pior caso).</param>
/// <param name="Width">Largura total do slot, incluindo o espaço até o próximo.</param>
/// <param name="PriceCapacity">Máximo de caracteres de preço que cabem sem relayout.</param>
/// <param name="ChangeCapacity">Máximo de caracteres de variação que cabem sem relayout.</param>
public readonly record struct SlotGeometry(
    double X,
    double SymbolWidth,
    double PriceX,
    double PriceWidth,
    double ChangeX,
    double ChangeWidth,
    double Width,
    int PriceCapacity,
    int ChangeCapacity);

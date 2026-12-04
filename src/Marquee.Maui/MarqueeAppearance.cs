using Microsoft.Maui.Graphics;

namespace Marquee.Maui;

/// <summary>
/// Parâmetros mínimos de aparência que o renderer precisa para medir e pintar.
/// O design final fica a cargo da plataforma; aqui só há valores neutros.
/// </summary>
public sealed record MarqueeAppearance
{
    /// <summary>Valores padrão.</summary>
    public static MarqueeAppearance Default { get; } = new();

    /// <summary>Família da fonte no Windows. No Mac é usada a fonte do sistema com dígitos monoespaçados.</summary>
    public string WindowsFontFamily { get; init; } = "Segoe UI";

    /// <summary>Tamanho da fonte (DIPs / points).</summary>
    public double FontSize { get; init; } = 13;

    /// <summary>Cor do código do ativo.</summary>
    public Color SymbolColor { get; init; } = Color.FromArgb("#E6E6E6");

    /// <summary>Cor de preço/variação em alta no dia.</summary>
    public Color UpColor { get; init; } = Color.FromArgb("#2EBD85");

    /// <summary>Cor de preço/variação em queda no dia.</summary>
    public Color DownColor { get; init; } = Color.FromArgb("#F6465D");

    /// <summary>Cor sem variação / sem cotação.</summary>
    public Color NeutralColor { get; init; } = Color.FromArgb("#9AA0A6");

    /// <summary>Cor do destaque de tick de alta.</summary>
    public Color FlashUpColor { get; init; } = Color.FromArgb("#2EBD85");

    /// <summary>Cor do destaque de tick de baixa.</summary>
    public Color FlashDownColor { get; init; } = Color.FromArgb("#F6465D");

    /// <summary>Opacidade inicial do destaque (decai até 0).</summary>
    public float FlashOpacity { get; init; } = 0.30f;

    /// <summary>Duração do destaque.</summary>
    public TimeSpan FlashDuration { get; init; } = TimeSpan.FromMilliseconds(600);
}

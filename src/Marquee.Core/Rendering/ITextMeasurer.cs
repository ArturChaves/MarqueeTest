namespace Marquee.Core.Rendering;

/// <summary>Papel do texto dentro do slot (cada um pode ter fonte/peso próprios).</summary>
public enum TextRole
{
    /// <summary>Código do ativo.</summary>
    Symbol,

    /// <summary>Último preço.</summary>
    Price,

    /// <summary>Variação percentual.</summary>
    Change,
}

/// <summary>Mede a largura de um texto com a fonte real da plataforma.</summary>
public interface ITextMeasurer
{
    /// <summary>Largura em pixels independentes de dispositivo (DIPs / points).</summary>
    double Measure(string text, TextRole role);
}

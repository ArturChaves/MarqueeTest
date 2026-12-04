namespace Marquee.Core;

/// <summary>Sentido de uma variação de preço.</summary>
public enum PriceDirection : sbyte
{
    /// <summary>Queda.</summary>
    Down = -1,

    /// <summary>Sem variação.</summary>
    Unchanged = 0,

    /// <summary>Alta.</summary>
    Up = 1,
}

using System.Globalization;

namespace Marquee.Core;

/// <summary>
/// Configuração do motor. Imutável depois de criada.
/// </summary>
public sealed class MarqueeOptions
{
    /// <summary>Cultura usada para formatar preços e variações. Padrão: pt-BR.</summary>
    public CultureInfo Culture { get; init; } = CultureInfo.GetCultureInfo("pt-BR");

    /// <summary>
    /// Intervalo em que as cotações acumuladas são aplicadas à UI.
    /// Não afeta a fluidez do scroll (que roda no compositor), só a frequência de troca de texto.
    /// </summary>
    public TimeSpan FlushInterval { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>Velocidade inicial do scroll, em pixels por segundo.</summary>
    public double PixelsPerSecond { get; init; } = 60;

    /// <summary>Máximo de dígitos inteiros do preço usado para reservar a largura fixa de cada slot.</summary>
    public int MaxPriceIntegerDigits { get; init; } = 6;

    /// <summary>Casas decimais da variação percentual.</summary>
    public int ChangeDecimals { get; init; } = 2;

    /// <summary>Máximo de dígitos inteiros da variação percentual (3 cobre até ±999,99%).</summary>
    public int MaxChangeIntegerDigits { get; init; } = 3;

    /// <summary>Espaço entre os campos de um slot (símbolo, preço, variação), em pixels.</summary>
    public double FieldSpacing { get; init; } = 6;

    /// <summary>Espaço entre slots, em pixels.</summary>
    public double SlotSpacing { get; init; } = 24;

    /// <summary>Texto exibido enquanto o ativo ainda não tem cotação.</summary>
    public string EmptyPriceText { get; init; } = "—";

    /// <summary>Texto exibido na variação enquanto o ativo ainda não tem cotação.</summary>
    public string EmptyChangeText { get; init; } = "—";

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Culture);
        ArgumentNullException.ThrowIfNull(EmptyPriceText);
        ArgumentNullException.ThrowIfNull(EmptyChangeText);
        if (FlushInterval <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(FlushInterval));
        if (!(PixelsPerSecond > 0) || double.IsInfinity(PixelsPerSecond)) throw new ArgumentOutOfRangeException(nameof(PixelsPerSecond));
        if (MaxPriceIntegerDigits is < 1 or > 12) throw new ArgumentOutOfRangeException(nameof(MaxPriceIntegerDigits));
        if (ChangeDecimals is < 0 or > QuoteFormatterLimits.MaxDecimals) throw new ArgumentOutOfRangeException(nameof(ChangeDecimals));
        if (MaxChangeIntegerDigits is < 1 or > 6) throw new ArgumentOutOfRangeException(nameof(MaxChangeIntegerDigits));
        if (FieldSpacing < 0) throw new ArgumentOutOfRangeException(nameof(FieldSpacing));
        if (SlotSpacing < 0) throw new ArgumentOutOfRangeException(nameof(SlotSpacing));
    }
}

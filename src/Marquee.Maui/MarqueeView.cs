using Marquee.Core;

namespace Marquee.Maui;

/// <summary>
/// View MAUI que hospeda o motor. Não tem lógica própria: só repassa propriedades ao handler.
/// </summary>
/// <remarks>
/// Uso: crie um <see cref="MarqueeEngine"/>, alimente-o com <see cref="MarqueeEngine.Post(string, decimal, decimal)"/>
/// a partir do feed (qualquer thread) e atribua a <see cref="Engine"/>.
/// Um engine atende uma view por vez.
/// </remarks>
public class MarqueeView : View
{
    /// <summary>Bindable de <see cref="Engine"/>.</summary>
    public static readonly BindableProperty EngineProperty =
        BindableProperty.Create(nameof(Engine), typeof(MarqueeEngine), typeof(MarqueeView));

    /// <summary>Bindable de <see cref="PixelsPerSecond"/>.</summary>
    public static readonly BindableProperty PixelsPerSecondProperty =
        BindableProperty.Create(nameof(PixelsPerSecond), typeof(double), typeof(MarqueeView), 60d,
            validateValue: (_, value) => value is double d && d > 0 && !double.IsInfinity(d));

    /// <summary>Bindable de <see cref="IsRunning"/>.</summary>
    public static readonly BindableProperty IsRunningProperty =
        BindableProperty.Create(nameof(IsRunning), typeof(bool), typeof(MarqueeView), true);

    /// <summary>Bindable de <see cref="Appearance"/>.</summary>
    public static readonly BindableProperty AppearanceProperty =
        BindableProperty.Create(nameof(Appearance), typeof(MarqueeAppearance), typeof(MarqueeView), MarqueeAppearance.Default);

    /// <summary>Cria a view com altura padrão de uma linha.</summary>
    public MarqueeView() => HeightRequest = 28;

    /// <summary>Motor que esta view renderiza.</summary>
    public MarqueeEngine? Engine
    {
        get => (MarqueeEngine?)GetValue(EngineProperty);
        set => SetValue(EngineProperty, value);
    }

    /// <summary>Velocidade do scroll. Alterar não reinicia o loop.</summary>
    public double PixelsPerSecond
    {
        get => (double)GetValue(PixelsPerSecondProperty);
        set => SetValue(PixelsPerSecondProperty, value);
    }

    /// <summary>Pausa/retoma preservando a posição.</summary>
    public bool IsRunning
    {
        get => (bool)GetValue(IsRunningProperty);
        set => SetValue(IsRunningProperty, value);
    }

    /// <summary>Fontes e cores usadas pelo renderer.</summary>
    public MarqueeAppearance Appearance
    {
        get => (MarqueeAppearance)GetValue(AppearanceProperty);
        set => SetValue(AppearanceProperty, value);
    }
}

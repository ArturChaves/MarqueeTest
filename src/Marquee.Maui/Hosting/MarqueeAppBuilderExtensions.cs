using Marquee.Maui.Handlers;

namespace Marquee.Maui.Hosting;

/// <summary>Registro do handler no app MAUI.</summary>
public static class MarqueeAppBuilderExtensions
{
    /// <summary>
    /// Registra <see cref="MarqueeView"/> → <see cref="MarqueeHandler"/>.
    /// Chamar em <c>MauiProgram.CreateMauiApp()</c>.
    /// </summary>
    public static MauiAppBuilder UseMarquee(this MauiAppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ConfigureMauiHandlers(handlers => handlers.AddHandler<MarqueeView, MarqueeHandler>());
        return builder;
    }
}

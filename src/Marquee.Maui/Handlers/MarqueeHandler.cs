using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Handlers;

#if WINDOWS
using PlatformView = Marquee.Maui.WinUI.MarqueePlatformView;
#elif MACCATALYST
using PlatformView = Marquee.Maui.MacCatalyst.MarqueePlatformView;
#endif

namespace Marquee.Maui.Handlers;

/// <summary>
/// Handler do <see cref="MarqueeView"/>. A parte compartilhada só mapeia propriedades;
/// criação da view nativa e ciclo de vida ficam nos arquivos de cada plataforma.
/// </summary>
public partial class MarqueeHandler : ViewHandler<MarqueeView, PlatformView>
{
    /// <summary>Mapeamento propriedade → plataforma.</summary>
    public static readonly IPropertyMapper<MarqueeView, MarqueeHandler> Mapper =
        new PropertyMapper<MarqueeView, MarqueeHandler>(ViewMapper)
        {
            [nameof(MarqueeView.Engine)] = MapEngine,
            [nameof(MarqueeView.PixelsPerSecond)] = MapPixelsPerSecond,
            [nameof(MarqueeView.IsRunning)] = MapIsRunning,
            [nameof(MarqueeView.Appearance)] = MapAppearance,
        };

    private readonly MarqueeSession _session = new();

    /// <summary>Cria o handler com o mapper padrão.</summary>
    public MarqueeHandler() : base(Mapper)
    {
    }

    private static void MapEngine(MarqueeHandler handler, MarqueeView view) =>
        handler._session.SetEngine(view.Engine);

    private static void MapPixelsPerSecond(MarqueeHandler handler, MarqueeView view) =>
        handler._session.SetSpeed(view.PixelsPerSecond);

    private static void MapIsRunning(MarqueeHandler handler, MarqueeView view) =>
        handler._session.SetRunning(view.IsRunning);

    private static void MapAppearance(MarqueeHandler handler, MarqueeView view)
    {
        handler.ApplyAppearance(view.Appearance ?? MarqueeAppearance.Default);
        handler._session.InvalidateLayout(); // fonte mudou → medidas mudaram
    }

    private IDispatcher ResolveDispatcher() =>
        VirtualView?.Dispatcher
        ?? Microsoft.Maui.Dispatching.Dispatcher.GetForCurrentThread()
        ?? throw new InvalidOperationException("MarqueeView precisa ser anexada na UI thread.");

    partial void ApplyAppearance(MarqueeAppearance appearance);
}

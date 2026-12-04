using Marquee.Maui.WinUI;

using WRoutedEventArgs = Microsoft.UI.Xaml.RoutedEventArgs;
using WSize = global::Windows.Foundation.Size;

namespace Marquee.Maui.Handlers;

public partial class MarqueeHandler
{
    private CompositionMarqueeRenderer? _renderer;

    /// <inheritdoc />
    protected override MarqueePlatformView CreatePlatformView() => new();

    /// <inheritdoc />
    protected override void ConnectHandler(MarqueePlatformView platformView)
    {
        base.ConnectHandler(platformView);

        _renderer = new CompositionMarqueeRenderer(platformView, VirtualView?.Appearance ?? MarqueeAppearance.Default);
        _session.SetRenderer(_renderer);

        platformView.Loaded += OnLoaded;
        platformView.Unloaded += OnUnloaded;
        platformView.ViewportChanged += OnViewportChanged;

        if (platformView.IsLoaded) _session.Attach(ResolveDispatcher());
    }

    /// <inheritdoc />
    protected override void DisconnectHandler(MarqueePlatformView platformView)
    {
        platformView.Loaded -= OnLoaded;
        platformView.Unloaded -= OnUnloaded;
        platformView.ViewportChanged -= OnViewportChanged;

        _session.Detach();
        _session.SetRenderer(null);
        _renderer?.Clear();
        _renderer = null;

        base.DisconnectHandler(platformView);
    }

    partial void ApplyAppearance(MarqueeAppearance appearance) => _renderer?.ApplyAppearance(appearance);

    private void OnLoaded(object sender, WRoutedEventArgs e) => _session.Attach(ResolveDispatcher());

    private void OnUnloaded(object sender, WRoutedEventArgs e) => _session.Detach();

    private void OnViewportChanged(object? sender, WSize size) => _session.SetViewport(size.Width, size.Height);
}

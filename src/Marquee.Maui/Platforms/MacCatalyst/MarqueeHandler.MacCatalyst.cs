using CoreGraphics;
using Foundation;
using Marquee.Maui.MacCatalyst;
using UIKit;

namespace Marquee.Maui.Handlers;

public partial class MarqueeHandler
{
    private CoreAnimationMarqueeRenderer? _renderer;
    private NSObject? _foregroundObserver;

    /// <inheritdoc />
    protected override MarqueePlatformView CreatePlatformView() => new();

    /// <inheritdoc />
    protected override void ConnectHandler(MarqueePlatformView platformView)
    {
        base.ConnectHandler(platformView);

        _renderer = new CoreAnimationMarqueeRenderer(platformView, VirtualView?.Appearance ?? MarqueeAppearance.Default);
        _session.SetRenderer(_renderer);

        platformView.AttachedToWindow += OnAttachedToWindow;
        platformView.DetachedFromWindow += OnDetachedFromWindow;
        platformView.ViewportChanged += OnViewportChanged;

        // O Core Animation remove animações de layers quando o app vai para background;
        // ao voltar, reconstruímos para reinstalar o loop.
        _foregroundObserver = UIApplication.Notifications.ObserveWillEnterForeground((_, _) => _session.InvalidateLayout());

        if (platformView.Window is not null) _session.Attach(ResolveDispatcher());
    }

    /// <inheritdoc />
    protected override void DisconnectHandler(MarqueePlatformView platformView)
    {
        platformView.AttachedToWindow -= OnAttachedToWindow;
        platformView.DetachedFromWindow -= OnDetachedFromWindow;
        platformView.ViewportChanged -= OnViewportChanged;

        _foregroundObserver?.Dispose();
        _foregroundObserver = null;

        _session.Detach();
        _session.SetRenderer(null);
        _renderer?.Clear();
        _renderer = null;

        base.DisconnectHandler(platformView);
    }

    partial void ApplyAppearance(MarqueeAppearance appearance) => _renderer?.ApplyAppearance(appearance);

    // Reanexar à janela também reinstala o loop (animações saem junto com a layer).
    private void OnAttachedToWindow(object? sender, EventArgs e) => _session.Attach(ResolveDispatcher());

    private void OnDetachedFromWindow(object? sender, EventArgs e) => _session.Detach();

    private void OnViewportChanged(object? sender, CGSize size) => _session.SetViewport((double)size.Width, (double)size.Height);
}

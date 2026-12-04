using CoreGraphics;
using UIKit;

namespace Marquee.Maui.MacCatalyst;

/// <summary>
/// View nativa: UIView recortada (viewport) contendo a faixa (<see cref="Strip"/>) cuja layer é
/// animada pelo Core Animation (render server, fora da main thread do app).
/// </summary>
public sealed class MarqueePlatformView : UIView
{
    private CGSize _lastSize;

    /// <summary>Cria a view.</summary>
    public MarqueePlatformView()
    {
        ClipsToBounds = true;
        UserInteractionEnabled = false;
        Strip = new UIView { UserInteractionEnabled = false };
        AddSubview(Strip);
    }

    /// <summary>Faixa animada.</summary>
    internal UIView Strip { get; }

    /// <summary>Altura visível atual.</summary>
    internal double ViewportHeight => (double)Bounds.Height;

    /// <summary>A view entrou numa janela.</summary>
    internal event EventHandler? AttachedToWindow;

    /// <summary>A view saiu da janela.</summary>
    internal event EventHandler? DetachedFromWindow;

    /// <summary>Tamanho visível mudou.</summary>
    internal event EventHandler<CGSize>? ViewportChanged;

    /// <inheritdoc />
    public override void MovedToWindow()
    {
        base.MovedToWindow();
        if (Window is null) DetachedFromWindow?.Invoke(this, EventArgs.Empty);
        else AttachedToWindow?.Invoke(this, EventArgs.Empty);
    }

    /// <inheritdoc />
    public override void LayoutSubviews()
    {
        base.LayoutSubviews();
        var size = Bounds.Size;
        if (size.Width != _lastSize.Width || size.Height != _lastSize.Height)
        {
            _lastSize = size;
            ViewportChanged?.Invoke(this, size);
        }
    }
}

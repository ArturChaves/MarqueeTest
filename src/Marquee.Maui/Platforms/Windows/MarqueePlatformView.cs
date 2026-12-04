// Aliases explícitos: o MAUI declara global usings (Microsoft.Maui.Graphics, Microsoft.Maui.Controls)
// com nomes que colidem com WinUI (Size, Grid, Thickness, SolidColorBrush…).
using WCanvas = Microsoft.UI.Xaml.Controls.Canvas;
using WRect = global::Windows.Foundation.Rect;
using WRectangleGeometry = Microsoft.UI.Xaml.Media.RectangleGeometry;
using WSize = global::Windows.Foundation.Size;
using WSizeChangedEventArgs = Microsoft.UI.Xaml.SizeChangedEventArgs;

namespace Marquee.Maui.WinUI;

/// <summary>
/// View nativa: um Canvas recortado (viewport) contendo a faixa (<see cref="Strip"/>) que é transladada
/// pelo compositor.
/// </summary>
/// <remarks>
/// Canvas foi escolhido porque não propaga medida: trocar o texto de um slot não reflui os demais
/// nem o layout do app ao redor.
/// </remarks>
public sealed class MarqueePlatformView : WCanvas
{
    private WSize _lastSize;

    /// <summary>Cria a view.</summary>
    public MarqueePlatformView()
    {
        Strip = new WCanvas { IsHitTestVisible = false };
        Children.Add(Strip);
        SizeChanged += OnSizeChanged;
    }

    /// <summary>Faixa animada.</summary>
    internal WCanvas Strip { get; }

    /// <summary>Altura visível atual.</summary>
    internal double ViewportHeight => _lastSize.Height;

    /// <summary>Disparado quando o tamanho visível muda.</summary>
    internal event EventHandler<WSize>? ViewportChanged;

    private void OnSizeChanged(object sender, WSizeChangedEventArgs e)
    {
        var size = e.NewSize;
        Clip = new WRectangleGeometry { Rect = new WRect(0, 0, size.Width, size.Height) };
        if (size.Width != _lastSize.Width || size.Height != _lastSize.Height)
        {
            _lastSize = size;
            ViewportChanged?.Invoke(this, size);
        }
    }
}

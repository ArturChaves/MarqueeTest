// Aliases: os global usings do MAUI têm nomes que colidem com WinUI (Size, Thickness, SolidColorBrush…).
using WCanvas = Microsoft.UI.Xaml.Controls.Canvas;
using WColor = global::Windows.UI.Color;
using WComposition = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview;
using WFontFamily = Microsoft.UI.Xaml.Media.FontFamily;
using WFontWeights = Microsoft.UI.Text.FontWeights;
using WIteration = Microsoft.UI.Composition.AnimationIterationBehavior;
using WRect = global::Windows.Foundation.Rect;
using WRectangleGeometry = Microsoft.UI.Xaml.Media.RectangleGeometry;
using WSize = global::Windows.Foundation.Size;
using WSolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WTextAlignment = Microsoft.UI.Xaml.TextAlignment;
using WTextBlock = Microsoft.UI.Xaml.Controls.TextBlock;

namespace Marquee;

/// <summary>
/// Windows: TextBlocks de largura fixa num Canvas (Canvas não propaga medida, então trocar um texto
/// não reflui os vizinhos) e scroll por animação de composição em Translation.X, que roda numa thread
/// do compositor independente da UI thread.
/// </summary>
public partial class MarqueeHandler
{
    private const string LoopProperty = "Translation.X";
    private const double FontSize = 13;

    private readonly WTextBlock _measureBlock = new();
    private WFontFamily? _font;
    private WCanvas? _strip;
    private WTextBlock[][] _priceBlocks = [];
    private WTextBlock[][] _changeBlocks = [];
    private WSolidColorBrush? _symbolBrush, _upBrush, _downBrush, _neutralBrush;

    protected override WCanvas CreatePlatformView()
    {
        var host = new WCanvas();
        _strip = new WCanvas { IsHitTestVisible = false };
        host.Children.Add(_strip);
        return host;
    }

    partial void ConnectPlatform()
    {
        _font = new WFontFamily("Segoe UI"); // dígitos tabulares por padrão
        _symbolBrush = Brush(0xE6, 0xE6, 0xE6);
        _upBrush = Brush(0x2E, 0xBD, 0x85);
        _downBrush = Brush(0xF6, 0x46, 0x5D);
        _neutralBrush = Brush(0x9A, 0xA0, 0xA6);
    }

    partial void UpdateClip(double width, double height) =>
        PlatformView.Clip = new WRectangleGeometry { Rect = new WRect(0, 0, width, height) };

    private partial double Measure(string text, bool bold)
    {
        Configure(_measureBlock, bold);
        _measureBlock.Text = text;
        _measureBlock.Measure(new WSize(double.PositiveInfinity, double.PositiveInfinity));
        return _measureBlock.DesiredSize.Width;
    }

    private partial void BuildSlots(double[] slotX, double[] symbolWidth, double priceWidth, double changeWidth)
    {
        var strip = _strip!;
        strip.Children.Clear();

        double lineHeight = _measureBlock.DesiredSize.Height; // da última medição, mesma fonte
        double top = Math.Max(0, Math.Round((_height - lineHeight) / 2));

        int count = slotX.Length;
        _priceBlocks = new WTextBlock[count][];
        _changeBlocks = new WTextBlock[count][];

        for (int i = 0; i < count; i++)
        {
            _priceBlocks[i] = new WTextBlock[_copies];
            _changeBlocks[i] = new WTextBlock[_copies];

            for (int c = 0; c < _copies; c++)
            {
                double x = c * _loopWidth + slotX[i];
                double priceX = x + symbolWidth[i] + FieldGap;
                double changeX = priceX + priceWidth + FieldGap;

                AddText(_symbols[i], x, top, symbolWidth[i], WTextAlignment.Left, bold: true, _symbolBrush!);
                _priceBlocks[i][c] = AddText(EmptyText, priceX, top, priceWidth, WTextAlignment.Right, bold: false, _neutralBrush!);
                _changeBlocks[i][c] = AddText(EmptyText, changeX, top, changeWidth, WTextAlignment.Right, bold: false, _neutralBrush!);
            }
        }

        strip.Width = _loopWidth * _copies;
        strip.Height = _height;
    }

    private partial void SetSlotText(int index, string price, string change, int direction)
    {
        var brush = direction > 0 ? _upBrush! : direction < 0 ? _downBrush! : _neutralBrush!;
        for (int c = 0; c < _copies; c++)
        {
            var p = _priceBlocks[index][c];
            var ch = _changeBlocks[index][c];
            p.Text = price;
            ch.Text = change;
            p.Foreground = brush;
            ch.Foreground = brush;
        }
    }

    private partial void StartLoop(double loopWidth, TimeSpan period)
    {
        WComposition.SetIsTranslationEnabled(_strip!, true);
        var visual = WComposition.GetElementVisual(_strip!);
        var compositor = visual.Compositor;

        var animation = compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 0f);
        animation.InsertKeyFrame(1f, -(float)loopWidth, compositor.CreateLinearEasingFunction());
        animation.Duration = period;
        animation.IterationBehavior = WIteration.Forever;
        visual.StartAnimation(LoopProperty, animation);
    }

    private partial void StopLoop()
    {
        if (_strip is not null) WComposition.GetElementVisual(_strip).StopAnimation(LoopProperty);
    }

    private partial void ClearSlots()
    {
        _strip?.Children.Clear();
        _priceBlocks = [];
        _changeBlocks = [];
    }

    private WTextBlock AddText(string text, double x, double top, double width, WTextAlignment alignment, bool bold, WSolidColorBrush brush)
    {
        var block = new WTextBlock { Text = text, Width = width, TextAlignment = alignment, Foreground = brush };
        Configure(block, bold);
        WCanvas.SetLeft(block, x);
        WCanvas.SetTop(block, top);
        _strip!.Children.Add(block);
        return block;
    }

    private void Configure(WTextBlock block, bool bold)
    {
        block.FontFamily = _font;
        block.FontSize = FontSize;
        block.FontWeight = bold ? WFontWeights.SemiBold : WFontWeights.Normal;
        block.IsTextScaleFactorEnabled = false; // a largura reservada não pode variar com a escala de texto do SO
    }

    private static WSolidColorBrush Brush(byte r, byte g, byte b) =>
        new(new WColor { A = 0xFF, R = r, G = g, B = b });
}

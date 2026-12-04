using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Marquee.Core;
using Marquee.Core.Layout;
using Marquee.Core.Rendering;

// Aliases explícitos para não colidir com os global usings do MAUI.
using MauiColor = Microsoft.Maui.Graphics.Color;
using WAnimationController = Microsoft.UI.Composition.AnimationController;
using WAnimationIterationBehavior = Microsoft.UI.Composition.AnimationIterationBehavior;
using WCanvas = Microsoft.UI.Xaml.Controls.Canvas;
using WColor = global::Windows.UI.Color;
using WColorBrush = Microsoft.UI.Composition.CompositionColorBrush;
using WCompositor = Microsoft.UI.Composition.Compositor;
using WElementComposition = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview;
using WFontFamily = Microsoft.UI.Xaml.Media.FontFamily;
using WFontWeights = Microsoft.UI.Text.FontWeights;
using WGrid = Microsoft.UI.Xaml.Controls.Grid;
using WHorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment;
using WScalarKeyFrameAnimation = Microsoft.UI.Composition.ScalarKeyFrameAnimation;
using WSize = global::Windows.Foundation.Size;
using WSolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WSpriteVisual = Microsoft.UI.Composition.SpriteVisual;
using WTextAlignment = Microsoft.UI.Xaml.TextAlignment;
using WTextBlock = Microsoft.UI.Xaml.Controls.TextBlock;
using WTextTrimming = Microsoft.UI.Xaml.TextTrimming;
using WTextWrapping = Microsoft.UI.Xaml.TextWrapping;
using WThickness = Microsoft.UI.Xaml.Thickness;
using WVerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment;

namespace Marquee.Maui.WinUI;

/// <summary>
/// Renderer Windows sobre WinUI 3 + Windows.UI.Composition (Microsoft.UI.Composition).
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item>Scroll: <c>ScalarKeyFrameAnimation</c> em <c>Translation.X</c> da faixa, executada pelo compositor
///   (thread independente da UI thread). Velocidade/pausa via <see cref="WAnimationController"/>, sem reiniciar.</item>
///   <item>Destaque de tick: <see cref="WSpriteVisual"/> filho de cada slot com animação de opacidade no compositor.</item>
///   <item>Texto: <see cref="WTextBlock"/> com largura fixa dentro de Canvas; a troca de texto não reflui vizinhos.</item>
/// </list>
/// </remarks>
internal sealed class CompositionMarqueeRenderer : IMarqueeRenderer, ITextMeasurer
{
    private const string LoopProperty = "Translation.X";
    private const string OpacityProperty = "Opacity";

    private readonly MarqueePlatformView _host;
    private readonly WCompositor _compositor;
    private readonly WTextBlock _measureBlock = new();

    private SlotVisual[][] _slots = [];
    private WAnimationController? _loopController;

    private MarqueeAppearance _appearance;
    private WFontFamily _fontFamily;
    private WSolidColorBrush _symbolBrush;
    private WSolidColorBrush _upBrush;
    private WSolidColorBrush _downBrush;
    private WSolidColorBrush _neutralBrush;
    private WColorBrush _flashUpBrush;
    private WColorBrush _flashDownBrush;
    private WScalarKeyFrameAnimation _flashAnimation;

    public CompositionMarqueeRenderer(MarqueePlatformView host, MarqueeAppearance appearance)
    {
        _host = host;
        _compositor = WElementComposition.GetElementVisual(host).Compositor;
        ApplyAppearance(appearance);
    }

    public ITextMeasurer Measurer => this;

    [MemberNotNull(nameof(_appearance), nameof(_fontFamily), nameof(_symbolBrush), nameof(_upBrush),
        nameof(_downBrush), nameof(_neutralBrush), nameof(_flashUpBrush), nameof(_flashDownBrush), nameof(_flashAnimation))]
    public void ApplyAppearance(MarqueeAppearance appearance)
    {
        _appearance = appearance;
        _fontFamily = new WFontFamily(appearance.WindowsFontFamily);
        _symbolBrush = new WSolidColorBrush(ToWin(appearance.SymbolColor));
        _upBrush = new WSolidColorBrush(ToWin(appearance.UpColor));
        _downBrush = new WSolidColorBrush(ToWin(appearance.DownColor));
        _neutralBrush = new WSolidColorBrush(ToWin(appearance.NeutralColor));
        _flashUpBrush = _compositor.CreateColorBrush(ToWin(appearance.FlashUpColor));
        _flashDownBrush = _compositor.CreateColorBrush(ToWin(appearance.FlashDownColor));

        // Animações de composição são templates: uma instância serve para todos os slots.
        _flashAnimation = _compositor.CreateScalarKeyFrameAnimation();
        _flashAnimation.InsertKeyFrame(0f, appearance.FlashOpacity);
        _flashAnimation.InsertKeyFrame(1f, 0f);
        _flashAnimation.Duration = appearance.FlashDuration;
        // O engine invalida o layout após trocar a aparência; o Build seguinte usa os novos valores.
    }

    // ───────────── ITextMeasurer ─────────────

    public double Measure(string text, TextRole role)
    {
        ConfigureText(_measureBlock, role);
        _measureBlock.Text = text;
        _measureBlock.Measure(new WSize(double.PositiveInfinity, double.PositiveInfinity));
        return _measureBlock.DesiredSize.Width;
    }

    // ───────────── IMarqueeRenderer ─────────────

    public void Build(MarqueeLayout layout, IReadOnlyList<string> symbols, string emptyPrice, string emptyChange)
    {
        StopLoop();
        var strip = _host.Strip;
        strip.Children.Clear();

        double height = _host.ViewportHeight;
        int slotCount = layout.Slots.Count;
        _slots = new SlotVisual[slotCount][];

        for (int s = 0; s < slotCount; s++)
        {
            var geometry = layout.Slots[s];
            var copies = new SlotVisual[layout.Copies];
            for (int c = 0; c < layout.Copies; c++)
            {
                var visual = CreateSlot(geometry, symbols[s], emptyPrice, emptyChange, height);
                WCanvas.SetLeft(visual.Root, c * layout.LoopWidth + geometry.X);
                strip.Children.Add(visual.Root);
                copies[c] = visual;
            }

            _slots[s] = copies;
        }

        strip.Width = layout.StripWidth;
        strip.Height = height;
    }

    public void SetSlot(int slot, string price, string change, PriceDirection dayDirection)
    {
        var brush = BrushFor(dayDirection);
        foreach (var visual in _slots[slot])
        {
            visual.Price.Text = price;
            visual.Change.Text = change;
            if (visual.Direction != dayDirection)
            {
                visual.Price.Foreground = brush;
                visual.Change.Foreground = brush;
                visual.Direction = dayDirection;
            }
        }
    }

    public void Flash(int slot, PriceDirection tickDirection)
    {
        var brush = tickDirection == PriceDirection.Up ? _flashUpBrush : _flashDownBrush;
        foreach (var visual in _slots[slot])
        {
            visual.Flash.Brush = brush;
            visual.Flash.StartAnimation(OpacityProperty, _flashAnimation);
        }
    }

    public void StartLoop(double loopWidth, TimeSpan period)
    {
        StopLoop();

        var strip = _host.Strip;
        WElementComposition.SetIsTranslationEnabled(strip, true);
        var visual = WElementComposition.GetElementVisual(strip);

        var animation = _compositor.CreateScalarKeyFrameAnimation();
        animation.InsertKeyFrame(0f, 0f);
        animation.InsertKeyFrame(1f, -(float)loopWidth, _compositor.CreateLinearEasingFunction());
        animation.Duration = period;
        animation.IterationBehavior = WAnimationIterationBehavior.Forever;

        visual.StartAnimation(LoopProperty, animation);
        _loopController = visual.TryGetAnimationController(LoopProperty);
    }

    public void SetPlaybackRate(double rate)
    {
        if (_loopController is null) return;
        if (rate <= 0)
        {
            _loopController.Pause();
            return;
        }

        _loopController.PlaybackRate = (float)rate;
        _loopController.Resume();
    }

    public void Clear()
    {
        StopLoop();
        _host.Strip.Children.Clear();
        _slots = [];
    }

    // ───────────── internos ─────────────

    private void StopLoop()
    {
        WElementComposition.GetElementVisual(_host.Strip).StopAnimation(LoopProperty);
        _loopController = null;
    }

    private SlotVisual CreateSlot(SlotGeometry geometry, string symbol, string emptyPrice, string emptyChange, double height)
    {
        var root = new WGrid { Width = geometry.Width, Height = height };

        var symbolText = CreateText(TextRole.Symbol, 0, geometry.SymbolWidth, WTextAlignment.Left);
        symbolText.Text = symbol;
        symbolText.Foreground = _symbolBrush;

        var priceText = CreateText(TextRole.Price, geometry.PriceX, geometry.PriceWidth, WTextAlignment.Right);
        priceText.Text = emptyPrice;
        priceText.Foreground = _neutralBrush;

        var changeText = CreateText(TextRole.Change, geometry.ChangeX, geometry.ChangeWidth, WTextAlignment.Right);
        changeText.Text = emptyChange;
        changeText.Foreground = _neutralBrush;

        root.Children.Add(symbolText);
        root.Children.Add(priceText);
        root.Children.Add(changeText);

        // Visual de composição puro, fora da árvore XAML: animar sua opacidade não toca a UI thread.
        var flash = _compositor.CreateSpriteVisual();
        flash.RelativeSizeAdjustment = Vector2.One;
        flash.Opacity = 0f;
        flash.Brush = _flashUpBrush;
        WElementComposition.SetElementChildVisual(root, flash);

        return new SlotVisual(root, priceText, changeText, flash);
    }

    private WTextBlock CreateText(TextRole role, double x, double width, WTextAlignment alignment)
    {
        var text = new WTextBlock
        {
            Width = width,
            Margin = new WThickness(x, 0, 0, 0),
            TextAlignment = alignment,
            HorizontalAlignment = WHorizontalAlignment.Left,
            VerticalAlignment = WVerticalAlignment.Center,
            TextWrapping = WTextWrapping.NoWrap,
            TextTrimming = WTextTrimming.None,
            IsTextScaleFactorEnabled = false, // largura reservada não pode variar com escala de texto do SO
        };
        ConfigureText(text, role);
        return text;
    }

    private void ConfigureText(WTextBlock text, TextRole role)
    {
        text.FontFamily = _fontFamily;
        text.FontSize = _appearance.FontSize;
        text.FontWeight = role == TextRole.Symbol ? WFontWeights.SemiBold : WFontWeights.Normal;
        text.IsTextScaleFactorEnabled = false;
    }

    private WSolidColorBrush BrushFor(PriceDirection direction) => direction switch
    {
        PriceDirection.Up => _upBrush,
        PriceDirection.Down => _downBrush,
        _ => _neutralBrush,
    };

    private static WColor ToWin(MauiColor color) => new()
    {
        A = (byte)Math.Round(color.Alpha * 255),
        R = (byte)Math.Round(color.Red * 255),
        G = (byte)Math.Round(color.Green * 255),
        B = (byte)Math.Round(color.Blue * 255),
    };

    private sealed class SlotVisual(WGrid root, WTextBlock price, WTextBlock change, WSpriteVisual flash)
    {
        public WGrid Root { get; } = root;
        public WTextBlock Price { get; } = price;
        public WTextBlock Change { get; } = change;
        public WSpriteVisual Flash { get; } = flash;
        public PriceDirection Direction { get; set; } = PriceDirection.Unchanged;
    }
}

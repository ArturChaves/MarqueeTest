using System.Diagnostics.CodeAnalysis;
using CoreAnimation;
using CoreGraphics;
using Foundation;
using Marquee.Core;
using Marquee.Core.Layout;
using Marquee.Core.Rendering;
using UIKit;

using MauiColor = Microsoft.Maui.Graphics.Color;

namespace Marquee.Maui.MacCatalyst;

/// <summary>
/// Renderer Mac Catalyst sobre UIKit + Core Animation.
/// </summary>
/// <remarks>
/// <list type="bullet">
///   <item>Scroll: <see cref="CABasicAnimation"/> em <c>transform.translation.x</c> da layer da faixa, repetição infinita,
///   timing linear. Depois do commit, os frames são calculados pelo render server, não pela main thread.</item>
///   <item>Velocidade/pausa: a animação é recriada a partir da fase atual (lida da presentation layer), sem salto.
///   Não usamos <c>layer.Speed</c> porque ele escalaria também as animações de destaque dos filhos.</item>
///   <item>Destaque de tick: animação de <c>opacity</c> numa subview de fundo, também no render server.</item>
///   <item>Texto: <see cref="UILabel"/> com frame fixo e fonte de dígitos monoespaçados.</item>
/// </list>
/// </remarks>
internal sealed class CoreAnimationMarqueeRenderer : IMarqueeRenderer, ITextMeasurer
{
    private const string LoopKey = "marquee.loop";
    private const string FlashKey = "marquee.flash";
    private const string TranslationKeyPath = "transform.translation.x";

    private readonly MarqueePlatformView _host;
    private SlotView[][] _slots = [];

    private double _loopWidth;
    private double _basePeriodSeconds;
    private double _rate = 1;

    private MarqueeAppearance _appearance;
    private UIFont _symbolFont;
    private UIFont _numberFont;
    private UIColor _symbolColor;
    private UIColor _upColor;
    private UIColor _downColor;
    private UIColor _neutralColor;
    private CGColor _flashUpColor;
    private CGColor _flashDownColor;
    private CABasicAnimation _flashAnimation;

    public CoreAnimationMarqueeRenderer(MarqueePlatformView host, MarqueeAppearance appearance)
    {
        _host = host;
        ApplyAppearance(appearance);
    }

    public ITextMeasurer Measurer => this;

    [MemberNotNull(nameof(_appearance), nameof(_symbolFont), nameof(_numberFont), nameof(_symbolColor), nameof(_upColor),
        nameof(_downColor), nameof(_neutralColor), nameof(_flashUpColor), nameof(_flashDownColor), nameof(_flashAnimation))]
    public void ApplyAppearance(MarqueeAppearance appearance)
    {
        _appearance = appearance;
        var size = (nfloat)appearance.FontSize;
        _symbolFont = UIFont.SystemFontOfSize(size, UIFontWeight.Semibold);
        // Dígitos com largura igual: o preço não "dança" dentro do campo a cada tick.
        _numberFont = UIFont.MonospacedDigitSystemFontOfSize(size, UIFontWeight.Regular);
        _symbolColor = ToUI(appearance.SymbolColor);
        _upColor = ToUI(appearance.UpColor);
        _downColor = ToUI(appearance.DownColor);
        _neutralColor = ToUI(appearance.NeutralColor);
        _flashUpColor = ToUI(appearance.FlashUpColor).CGColor;
        _flashDownColor = ToUI(appearance.FlashDownColor).CGColor;

        // AddAnimation copia o objeto, então uma instância serve para todos os slots.
        _flashAnimation = CABasicAnimation.FromKeyPath("opacity");
        _flashAnimation.From = NSNumber.FromFloat(appearance.FlashOpacity);
        _flashAnimation.To = NSNumber.FromFloat(0f);
        _flashAnimation.Duration = appearance.FlashDuration.TotalSeconds;
    }

    // ───────────── ITextMeasurer ─────────────

    public double Measure(string text, TextRole role)
    {
        using var value = new NSString(text);
        var size = value.GetSizeUsingAttributes(new UIStringAttributes { Font = FontFor(role) });
        return (double)size.Width;
    }

    // ───────────── IMarqueeRenderer ─────────────

    public void Build(MarqueeLayout layout, IReadOnlyList<string> symbols, string emptyPrice, string emptyChange)
    {
        StopLoop();
        var strip = _host.Strip;
        foreach (var child in strip.Subviews) child.RemoveFromSuperview();

        double height = _host.ViewportHeight;
        int slotCount = layout.Slots.Count;
        _slots = new SlotView[slotCount][];

        for (int s = 0; s < slotCount; s++)
        {
            var geometry = layout.Slots[s];
            var copies = new SlotView[layout.Copies];
            for (int c = 0; c < layout.Copies; c++)
            {
                var view = CreateSlot(geometry, symbols[s], emptyPrice, emptyChange, height);
                view.Root.Frame = new CGRect(c * layout.LoopWidth + geometry.X, 0, geometry.Width, height);
                strip.AddSubview(view.Root);
                copies[c] = view;
            }

            _slots[s] = copies;
        }

        // Transform é identidade aqui (StopLoop), então definir o frame é seguro.
        strip.Frame = new CGRect(0, 0, layout.StripWidth, height);
    }

    public void SetSlot(int slot, string price, string change, PriceDirection dayDirection)
    {
        var color = ColorFor(dayDirection);
        foreach (var view in _slots[slot])
        {
            view.Price.Text = price;
            view.Change.Text = change;
            if (view.Direction != dayDirection)
            {
                view.Price.TextColor = color;
                view.Change.TextColor = color;
                view.Direction = dayDirection;
            }
        }
    }

    public void Flash(int slot, PriceDirection tickDirection)
    {
        var color = tickDirection == PriceDirection.Up ? _flashUpColor : _flashDownColor;
        foreach (var view in _slots[slot])
        {
            // Layer de UIView não tem ações implícitas: a troca de cor não anima sozinha.
            view.Flash.Layer.BackgroundColor = color;
            view.Flash.Layer.AddAnimation(_flashAnimation, FlashKey); // mesma chave substitui o destaque anterior
        }
    }

    public void StartLoop(double loopWidth, TimeSpan period)
    {
        _loopWidth = loopWidth;
        _basePeriodSeconds = period.TotalSeconds;
        _rate = 1;
        Run(phase: 0);
    }

    public void SetPlaybackRate(double rate)
    {
        if (_loopWidth <= 0) return;
        double phase = CurrentPhase();
        _rate = Math.Max(0, rate);
        Run(phase);
    }

    public void Clear()
    {
        StopLoop();
        foreach (var child in _host.Strip.Subviews) child.RemoveFromSuperview();
        _slots = [];
        _loopWidth = 0;
    }

    // ───────────── internos ─────────────

    /// <summary>Inicia (ou congela, se rate = 0) o loop a partir da fase indicada (0..1).</summary>
    private void Run(double phase)
    {
        var layer = _host.Strip.Layer;
        layer.RemoveAnimation(LoopKey);

        if (_rate <= 0)
        {
            // Pausado: fixa o modelo na posição atual. Sem animação rodando, custo zero.
            SetModelTranslation(layer, -phase * _loopWidth);
            return;
        }

        SetModelTranslation(layer, 0);

        double duration = _basePeriodSeconds / _rate;
        var animation = CABasicAnimation.FromKeyPath(TranslationKeyPath);
        animation.From = NSNumber.FromDouble(0);
        animation.To = NSNumber.FromDouble(-_loopWidth);
        animation.Duration = duration;
        animation.TimeOffset = phase * duration; // continua de onde estava
        animation.RepeatCount = float.PositiveInfinity;
        animation.TimingFunction = CAMediaTimingFunction.FromName(CAMediaTimingFunction.Linear);
        animation.RemovedOnCompletion = false;
        layer.AddAnimation(animation, LoopKey);
    }

    private void StopLoop()
    {
        var layer = _host.Strip.Layer;
        layer.RemoveAnimation(LoopKey);
        SetModelTranslation(layer, 0);
    }

    /// <summary>Fase atual (0..1) lida da presentation layer, que reflete o que está na tela.</summary>
    private double CurrentPhase()
    {
        if (_loopWidth <= 0) return 0;
        var layer = _host.Strip.Layer;
        var source = layer.PresentationLayer ?? layer;
        double translation = source.ValueForKeyPath(new NSString(TranslationKeyPath)) is NSNumber number
            ? number.DoubleValue
            : 0;

        double phase = -translation / _loopWidth;
        phase -= Math.Floor(phase);
        return phase;
    }

    private static void SetModelTranslation(CALayer layer, double x)
    {
        CATransaction.Begin();
        CATransaction.DisableActions = true;
        layer.Transform = x == 0 ? CATransform3D.Identity : CATransform3D.MakeTranslation((nfloat)x, 0, 0);
        CATransaction.Commit();
    }

    private SlotView CreateSlot(SlotGeometry geometry, string symbol, string emptyPrice, string emptyChange, double height)
    {
        var root = new UIView { UserInteractionEnabled = false };

        var flash = new UIView(new CGRect(0, 0, geometry.Width, height)) { UserInteractionEnabled = false };
        flash.Layer.Opacity = 0f;
        root.AddSubview(flash); // atrás do texto

        root.AddSubview(CreateLabel(TextRole.Symbol, 0, geometry.SymbolWidth, height, UITextAlignment.Left, symbol, _symbolColor));
        var price = CreateLabel(TextRole.Price, geometry.PriceX, geometry.PriceWidth, height, UITextAlignment.Right, emptyPrice, _neutralColor);
        var change = CreateLabel(TextRole.Change, geometry.ChangeX, geometry.ChangeWidth, height, UITextAlignment.Right, emptyChange, _neutralColor);
        root.AddSubview(price);
        root.AddSubview(change);

        return new SlotView(root, price, change, flash);
    }

    private UILabel CreateLabel(TextRole role, double x, double width, double height, UITextAlignment alignment, string text, UIColor color) =>
        new(new CGRect(x, 0, width, height))
        {
            Font = FontFor(role),
            TextAlignment = alignment,
            TextColor = color,
            Text = text,
            Lines = 1,
            UserInteractionEnabled = false,
        };

    private UIFont FontFor(TextRole role) => role == TextRole.Symbol ? _symbolFont : _numberFont;

    private UIColor ColorFor(PriceDirection direction) => direction switch
    {
        PriceDirection.Up => _upColor,
        PriceDirection.Down => _downColor,
        _ => _neutralColor,
    };

    private static UIColor ToUI(MauiColor color) =>
        UIColor.FromRGBA((nfloat)color.Red, (nfloat)color.Green, (nfloat)color.Blue, (nfloat)color.Alpha);

    private sealed class SlotView(UIView root, UILabel price, UILabel change, UIView flash)
    {
        public UIView Root { get; } = root;
        public UILabel Price { get; } = price;
        public UILabel Change { get; } = change;
        public UIView Flash { get; } = flash;
        public PriceDirection Direction { get; set; } = PriceDirection.Unchanged;
    }
}

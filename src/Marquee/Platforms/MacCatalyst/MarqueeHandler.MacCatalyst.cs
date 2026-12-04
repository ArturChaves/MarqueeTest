using CoreAnimation;
using CoreGraphics;
using Foundation;
using UIKit;

namespace Marquee;

/// <summary>
/// Mac Catalyst: UILabels de frame fixo numa UIView e scroll por CABasicAnimation em
/// transform.translation.x. Depois do commit, o render server do Core Animation calcula os frames;
/// a main thread do app não participa.
/// </summary>
public partial class MarqueeHandler
{
    private const string LoopKey = "marquee.loop";
    private const float FontSize = 13;

    private static readonly UIFont SymbolFont = UIFont.SystemFontOfSize(FontSize, UIFontWeight.Semibold);
    // Dígitos de largura igual: o preço não "dança" dentro do campo.
    private static readonly UIFont NumberFont = UIFont.MonospacedDigitSystemFontOfSize(FontSize, UIFontWeight.Regular);
    private static readonly UIColor SymbolColor = UIColor.FromRGB(0xE6, 0xE6, 0xE6);
    private static readonly UIColor UpColor = UIColor.FromRGB(0x2E, 0xBD, 0x85);
    private static readonly UIColor DownColor = UIColor.FromRGB(0xF6, 0x46, 0x5D);
    private static readonly UIColor NeutralColor = UIColor.FromRGB(0x9A, 0xA0, 0xA6);

    private UIView? _strip;
    private UILabel[][] _priceLabels = [];
    private UILabel[][] _changeLabels = [];
    private NSObject? _foregroundObserver;

    protected override UIView CreatePlatformView()
    {
        var host = new UIView { ClipsToBounds = true, UserInteractionEnabled = false };
        _strip = new UIView { UserInteractionEnabled = false };
        host.AddSubview(_strip);
        return host;
    }

    partial void ConnectPlatform() =>
        // O Core Animation remove animações quando o app vai para background; ao voltar, reinstala.
        _foregroundObserver = UIApplication.Notifications.ObserveWillEnterForeground((_, _) => Rebuild());

    partial void DisconnectPlatform()
    {
        _foregroundObserver?.Dispose();
        _foregroundObserver = null;
    }

    private partial double Measure(string text, bool bold)
    {
        using var value = new NSString(text);
        return (double)value.GetSizeUsingAttributes(new UIStringAttributes { Font = bold ? SymbolFont : NumberFont }).Width;
    }

    private partial void BuildSlots(double[] slotX, double[] symbolWidth, double priceWidth, double changeWidth)
    {
        var strip = _strip!;
        ClearSlots();

        int count = slotX.Length;
        _priceLabels = new UILabel[count][];
        _changeLabels = new UILabel[count][];

        for (int i = 0; i < count; i++)
        {
            _priceLabels[i] = new UILabel[_copies];
            _changeLabels[i] = new UILabel[_copies];

            for (int c = 0; c < _copies; c++)
            {
                double x = c * _loopWidth + slotX[i];
                double priceX = x + symbolWidth[i] + FieldGap;
                double changeX = priceX + priceWidth + FieldGap;

                strip.AddSubview(Label(_symbols[i], x, symbolWidth[i], UITextAlignment.Left, SymbolFont, SymbolColor));
                strip.AddSubview(_priceLabels[i][c] = Label(EmptyText, priceX, priceWidth, UITextAlignment.Right, NumberFont, NeutralColor));
                strip.AddSubview(_changeLabels[i][c] = Label(EmptyText, changeX, changeWidth, UITextAlignment.Right, NumberFont, NeutralColor));
            }
        }

        // StopLoop já devolveu o transform à identidade, então definir o frame é seguro.
        strip.Frame = new CGRect(0, 0, _loopWidth * _copies, _height);
    }

    private partial void SetSlotText(int index, string price, string change, int direction)
    {
        var color = direction > 0 ? UpColor : direction < 0 ? DownColor : NeutralColor;
        for (int c = 0; c < _copies; c++)
        {
            var p = _priceLabels[index][c];
            var ch = _changeLabels[index][c];
            p.Text = price;
            ch.Text = change;
            p.TextColor = color;
            ch.TextColor = color;
        }
    }

    private partial void StartLoop(double loopWidth, TimeSpan period)
    {
        var animation = CABasicAnimation.FromKeyPath("transform.translation.x");
        animation.From = NSNumber.FromDouble(0);
        animation.To = NSNumber.FromDouble(-loopWidth);
        animation.Duration = period.TotalSeconds;
        animation.RepeatCount = float.PositiveInfinity;
        animation.TimingFunction = CAMediaTimingFunction.FromName(CAMediaTimingFunction.Linear);
        animation.RemovedOnCompletion = false;
        _strip!.Layer.AddAnimation(animation, LoopKey);
    }

    private partial void StopLoop() => _strip?.Layer.RemoveAnimation(LoopKey);

    private partial void ClearSlots()
    {
        if (_strip is not null)
        {
            foreach (var child in _strip.Subviews) child.RemoveFromSuperview();
        }

        _priceLabels = [];
        _changeLabels = [];
    }

    private UILabel Label(string text, double x, double width, UITextAlignment alignment, UIFont font, UIColor color) =>
        new(new CGRect(x, 0, width, _height))
        {
            Text = text,
            Font = font,
            TextColor = color,
            TextAlignment = alignment,
            Lines = 1,
            UserInteractionEnabled = false,
        };
}

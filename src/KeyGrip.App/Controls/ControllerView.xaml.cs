using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using KeyGrip.Core;

namespace KeyGrip.App.Controls;

/// <summary>A hand-drawn Xbox-style controller that mirrors the live virtual pad state.</summary>
public partial class ControllerView : UserControl
{
    private static readonly Color Ink = Color.FromRgb(0x10, 0x17, 0x0C);
    private static readonly Color Lime = Color.FromRgb(0xC7, 0xF4, 0x64);
    private static readonly Color Warm = Color.FromRgb(0xFF, 0x9F, 0x5A);
    private static readonly Color Muted = Color.FromRgb(0x92, 0xA2, 0xB4);
    private static readonly Color ButtonIdle = Color.FromRgb(0x22, 0x31, 0x3F);
    private static readonly Color PanelIdle = Color.FromRgb(0x1C, 0x2A, 0x38);
    private static readonly Color PanelBorder = Color.FromRgb(0x35, 0x49, 0x5D);
    private static readonly Color RingBorder = Color.FromRgb(0x40, 0x56, 0x6B);
    private static readonly Color ColorGreen = Color.FromRgb(0x8C, 0xE3, 0x6A);
    private static readonly Color ColorRed = Color.FromRgb(0xFF, 0x7B, 0x71);
    private static readonly Color ColorBlue = Color.FromRgb(0x62, 0xB8, 0xFF);
    private static readonly Color ColorYellow = Color.FromRgb(0xFF, 0xD1, 0x66);

    private PadFrame _frame;
    private bool _hasFrame;

    public ControllerView()
    {
        InitializeComponent();
        SetFrame(PadFrame.Neutral);
    }

    public void SetFrame(PadFrame frame)
    {
        if (_hasFrame && frame == _frame)
        {
            return;
        }

        _frame = frame;
        _hasFrame = true;

        ApplyFace(AFill, AText, IsDown(frame, PadControl.A), ColorGreen, Color.FromRgb(0x1F, 0x32, 0x20));
        ApplyFace(BFill, BText, IsDown(frame, PadControl.B), ColorRed, Color.FromRgb(0x35, 0x21, 0x22));
        ApplyFace(XFill, XText, IsDown(frame, PadControl.X), ColorBlue, Color.FromRgb(0x19, 0x2C, 0x3E));
        ApplyFace(YFill, YText, IsDown(frame, PadControl.Y), ColorYellow, Color.FromRgb(0x35, 0x2F, 0x1C));

        ApplyShoulder(LeftBumperShape, LeftBumperText, IsDown(frame, PadControl.LeftBumper));
        ApplyShoulder(RightBumperShape, RightBumperText, IsDown(frame, PadControl.RightBumper));
        ApplyShoulder(LeftTriggerShape, LeftTriggerText, frame.LeftTrigger > 0);
        ApplyShoulder(RightTriggerShape, RightTriggerText, frame.RightTrigger > 0);

        ApplyRoundButton(BackShape, IsDown(frame, PadControl.Back));
        ApplyRoundButton(StartShape, IsDown(frame, PadControl.Start));
        ApplyDPad(DPadUpShape, IsDown(frame, PadControl.DPadUp));
        ApplyDPad(DPadDownShape, IsDown(frame, PadControl.DPadDown));
        ApplyDPad(DPadLeftShape, IsDown(frame, PadControl.DPadLeft));
        ApplyDPad(DPadRightShape, IsDown(frame, PadControl.DPadRight));

        ApplyStickRing(LeftStickRing, IsDown(frame, PadControl.LeftStickClick));
        ApplyStickRing(RightStickRing, IsDown(frame, PadControl.RightStickClick));
        MoveStick(LeftStickCap, frame.LeftX, frame.LeftY);
        MoveStick(RightStickCap, frame.RightX, frame.RightY);
    }

    private static bool IsDown(PadFrame frame, PadControl control) =>
        (frame.Buttons & PadControls.Get(control).ButtonMask) != 0;

    private static void ApplyFace(
        Ellipse fill,
        TextBlock text,
        bool lit,
        Color color,
        Color idleFill)
    {
        fill.Fill = Frozen(lit ? color : idleFill);
        fill.Stroke = Frozen(color);
        text.Foreground = Frozen(lit ? Ink : color);
        fill.Effect = lit ? Glow(color) : null;
    }

    private static void ApplyShoulder(Border shape, TextBlock text, bool lit)
    {
        shape.Background = Frozen(lit ? Warm : PanelIdle);
        shape.BorderBrush = Frozen(lit ? Warm : PanelBorder);
        text.Foreground = Frozen(lit ? Ink : Muted);
        shape.Effect = lit ? Glow(Warm) : null;
    }

    private static void ApplyRoundButton(Ellipse shape, bool lit)
    {
        shape.Fill = Frozen(lit ? Lime : ButtonIdle);
        shape.Stroke = Frozen(lit ? Lime : RingBorder);
        shape.Effect = lit ? Glow(Lime) : null;
    }

    private static void ApplyDPad(Border shape, bool lit)
    {
        shape.Background = Frozen(lit ? Lime : ButtonIdle);
        shape.BorderBrush = Frozen(lit ? Lime : RingBorder);
        shape.Effect = lit ? Glow(Lime) : null;
    }

    private static void ApplyStickRing(Ellipse ring, bool lit)
    {
        ring.Stroke = Frozen(lit ? Lime : RingBorder);
        ring.Effect = lit ? Glow(Lime) : null;
    }

    private static void MoveStick(Ellipse cap, short x, short y)
    {
        const double travel = 9.0;
        if (cap.RenderTransform is TranslateTransform transform)
        {
            double normalizedX = Math.Clamp(x / 32767.0, -1.0, 1.0);
            double normalizedY = Math.Clamp(y / 32767.0, -1.0, 1.0);
            transform.X = normalizedX * travel;
            transform.Y = -normalizedY * travel;
        }
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static DropShadowEffect Glow(Color color)
    {
        var effect = new DropShadowEffect
        {
            Color = color,
            BlurRadius = 18,
            ShadowDepth = 0,
            Opacity = 0.8,
        };
        effect.Freeze();
        return effect;
    }
}

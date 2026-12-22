using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;

namespace Tutton.Controls;

/// <summary>
/// 누르거나 끌어서, 또는 방향키로 한 점을 고르는 판. X와 Y는 왼쪽 위가 0, 오른쪽 아래가 1이다.
/// 색을 고르는 네모판과, 높이를 낮추고 <see cref="IsBar"/>를 켠 색상 막대에 함께 쓴다.
/// </summary>
public sealed class ColorPad : FrameworkElement
{
    private const double KnobRadius = 7;

    public static readonly DependencyProperty XProperty = RegisterPosition(nameof(X));
    public static readonly DependencyProperty YProperty = RegisterPosition(nameof(Y));
    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty TintProperty = Register<Brush?>(nameof(Tint), null);
    public static readonly DependencyProperty ShadeProperty = Register<Brush?>(nameof(Shade), null);
    public static readonly DependencyProperty KnobFillProperty = Register<Brush?>(nameof(KnobFill), null);
    public static readonly DependencyProperty RadiusProperty = Register(nameof(Radius), 0d);

    public double X { get => (double)GetValue(XProperty); set => SetValue(XProperty, value); }
    public double Y { get => (double)GetValue(YProperty); set => SetValue(YProperty, value); }

    /// <summary>아래에서부터 차례로 겹쳐 칠하는 세 겹.</summary>
    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Tint { get => (Brush?)GetValue(TintProperty); set => SetValue(TintProperty, value); }
    public Brush? Shade { get => (Brush?)GetValue(ShadeProperty); set => SetValue(ShadeProperty, value); }

    public Brush? KnobFill { get => (Brush?)GetValue(KnobFillProperty); set => SetValue(KnobFillProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }

    /// <summary>왼쪽과 오른쪽으로만 움직이는 막대인지. 위아래 방향키도 좌우처럼 쓴다.</summary>
    public bool IsBar { get; set; }

    /// <summary>방향키 한 번에 움직이는 정도.</summary>
    public double Step { get; set; } = 0.02;

    protected override void OnRender(DrawingContext dc)
    {
        var area = new Rect(RenderSize);
        foreach (var layer in new[] { Fill, Tint, Shade })
            dc.DrawRoundedRectangle(layer, null, area, Radius, Radius);

        // 어떤 색 위에서도 보이도록 흰 고리의 바깥에 어두운 선을 하나 더 두른다.
        var knob = new Point(X * area.Width, IsBar ? area.Height / 2 : Y * area.Height);
        dc.DrawEllipse(null, new Pen(new SolidColorBrush(Color.FromArgb(0x8C, 0, 0, 0)), 1), knob, KnobRadius + 1.5, KnobRadius + 1.5);
        dc.DrawEllipse(KnobFill, new Pen(Brushes.White, 2), knob, KnobRadius, KnobRadius);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        CaptureMouse(); // 판 밖으로 나가도 계속 따라온다.
        MoveTo(e.GetPosition(this));
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsMouseCaptured)
            MoveTo(e.GetPosition(this));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var (dx, dy) = e.Key switch
        {
            Key.Left => (-Step, 0d),
            Key.Right => (Step, 0d),
            Key.Up => IsBar ? (Step, 0d) : (0d, -Step),
            Key.Down => IsBar ? (-Step, 0d) : (0d, Step),
            _ => default,
        };
        if ((dx, dy) == default)
            return;
        Pick(X + dx, Y + dy);
        e.Handled = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    private void MoveTo(Point point) => Pick(point.X / ActualWidth, point.Y / ActualHeight);

    private void Pick(double x, double y)
    {
        // SetValue는 바인딩을 지워 버리므로 값만 바꾼다.
        SetCurrentValue(XProperty, Math.Clamp(x, 0, 1));
        if (!IsBar)
            SetCurrentValue(YProperty, Math.Clamp(y, 0, 1));
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(ColorPad),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));

    private static DependencyProperty RegisterPosition(string name) =>
        DependencyProperty.Register(name, typeof(double), typeof(ColorPad),
            new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
}

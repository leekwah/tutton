using System.Windows;
using System.Windows.Media;

namespace TodoList.Controls;

/// <summary>
/// 안으로 들어간 면. WPF의 DropShadowEffect는 바깥 그림자만 만들기 때문에,
/// 조금씩 어긋난 반투명 면을 겹쳐 안쪽 그림자를 직접 그린다.
/// Effect가 아니라 벡터라서 위에 놓인 글자를 비트맵으로 만들지 않는다.
/// </summary>
public sealed class InsetSurface : FrameworkElement
{
    private const int Steps = 5;

    public static readonly DependencyProperty FillProperty = Register<Brush?>(nameof(Fill), null);
    public static readonly DependencyProperty StrokeProperty = Register<Brush?>(nameof(Stroke), null);
    public static readonly DependencyProperty StrokeThicknessProperty = Register(nameof(StrokeThickness), 0d);
    public static readonly DependencyProperty CornerRadiusProperty = Register(nameof(CornerRadius), default(CornerRadius));
    public static readonly DependencyProperty ShadowColorProperty = Register(nameof(ShadowColor), Colors.Transparent);
    public static readonly DependencyProperty HighlightColorProperty = Register(nameof(HighlightColor), Colors.Transparent);

    public Brush? Fill { get => (Brush?)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public double StrokeThickness { get => (double)GetValue(StrokeThicknessProperty); set => SetValue(StrokeThicknessProperty, value); }
    public CornerRadius CornerRadius { get => (CornerRadius)GetValue(CornerRadiusProperty); set => SetValue(CornerRadiusProperty, value); }
    public Color ShadowColor { get => (Color)GetValue(ShadowColorProperty); set => SetValue(ShadowColorProperty, value); }
    public Color HighlightColor { get => (Color)GetValue(HighlightColorProperty); set => SetValue(HighlightColorProperty, value); }

    protected override void OnRender(DrawingContext dc)
    {
        var inner = new Rect(RenderSize);
        if (inner.Width <= 2 * StrokeThickness || inner.Height <= 2 * StrokeThickness)
            return;
        inner.Inflate(-StrokeThickness, -StrokeThickness);
        var radius = Math.Max(0, Math.Min(CornerRadius.TopLeft, RenderSize.Height / 2) - StrokeThickness);

        dc.DrawRoundedRectangle(Fill, null, inner, radius, radius);

        // 빛이 왼쪽 위에서 온다는 규칙을 튀어나온 면과 맞춘다. 왼쪽 위는 어둡게, 오른쪽 아래는 밝게.
        dc.PushClip(new RectangleGeometry(inner, radius, radius));
        for (var i = 1; i <= Steps; i++)
        {
            DrawRim(dc, inner, radius, offset: i * 0.8, ShadowColor);
            DrawRim(dc, inner, radius, offset: i * -0.4, HighlightColor);
        }
        dc.Pop();

        if (Stroke is not null && StrokeThickness > 0)
        {
            var half = StrokeThickness / 2;
            var edge = new Rect(RenderSize);
            edge.Inflate(-half, -half);
            dc.DrawRoundedRectangle(null, new Pen(Stroke, StrokeThickness), edge, radius + half, radius + half);
        }
    }

    /// <summary>면을 offset만큼 옮긴 구멍만 빼고 칠한다. 옮긴 방향의 반대쪽 가장자리에만 색이 남는다.</summary>
    private static void DrawRim(DrawingContext dc, Rect inner, double radius, double offset, Color color)
    {
        var outer = inner;
        outer.Inflate(20, 20);
        var hole = inner;
        hole.Offset(offset, offset);

        var rim = new GeometryGroup { FillRule = FillRule.EvenOdd };
        rim.Children.Add(new RectangleGeometry(outer));
        rim.Children.Add(new RectangleGeometry(hole, radius, radius));
        color.A = (byte)(color.A / Steps);
        dc.DrawGeometry(new SolidColorBrush(color), null, rim);
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) =>
        DependencyProperty.Register(name, typeof(T), typeof(InsetSurface),
            new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}

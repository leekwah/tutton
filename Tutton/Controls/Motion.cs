using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tutton.Controls;

/// <summary>
/// 화면의 짧은 움직임. 크기와 빠르기의 비율을 모두 여기에서 정하고, 길이는 설정을 따른다.
/// 자리나 크기(Height, Margin)가 아니라 RenderTransform과 Opacity만 바꾼다. 그래야 움직이는 동안 배치를 다시 계산하지 않아 가볍다.
/// </summary>
public static class Motion
{
    /// <summary>나타나거나 옮겨 가는 시간. 나머지 시간은 모두 여기에 비례한다. 0이면 움직이지 않는다.</summary>
    public static TimeSpan Time { get; set; }

    /// <summary>사라질 때는 기다리는 느낌이 들지 않도록 더 짧다.</summary>
    private static TimeSpan LeaveTime => Time * 0.65;

    private static TimeSpan PressTime => Time * 0.25;

    /// <summary>나타나고 사라질 때의 크기.</summary>
    public const double Small = 0.95;

    /// <summary>나타나고 사라질 때 옮겨 가는 거리.</summary>
    public const double Far = 10;

    private const double PressedScale = 0.91, DipScale = 0.98, LiftedScale = 1.03;

    /// <summary>처음에 빠르고 끝에서 느려진다.</summary>
    private static readonly IEasingFunction Settle = Frozen(new CubicEase { EasingMode = EasingMode.EaseOut });
    private static readonly IEasingFunction Leave = Frozen(new CubicEase { EasingMode = EasingMode.EaseIn });

    /// <summary>사라지는 중인 요소와 그 끝을 기다리는 타이머.</summary>
    private static readonly ConditionalWeakTable<UIElement, DispatcherTimer> Leaving = [];

    /// <summary>설정에서 시간을 0으로 두면 움직임 없이 바로 바뀐다. Windows 설정의 "애니메이션 효과"는 일부러 보지 않는다.</summary>
    public static bool IsOn => Time > TimeSpan.Zero;

    // ───────── 나타나기와 사라지기 ─────────

    /// <summary>이미 화면에 있는 요소가 <paramref name="from"/>만큼 떨어진 곳에서 제자리로 오며 나타난다. 사라지던 중이면 그 자리에서 되돌아온다.</summary>
    /// <param name="origin">커지는 기준점. (0.5, 0)이면 위쪽 가운데다.</param>
    public static void Appear(UIElement element, Vector from = default, double scale = 1, Point? origin = null)
    {
        var turnsBack = Leaving.TryGetValue(element, out _);
        StopLeaving(element);
        if (!IsOn)
        {
            Reset(element);
            return;
        }
        var (size, place) = PartsOf(element, origin);
        Animate(element, UIElement.OpacityProperty, turnsBack ? null : 0, 1, Time * 0.7);
        Animate(size, ScaleTransform.ScaleXProperty, turnsBack ? null : scale, 1, Time);
        Animate(size, ScaleTransform.ScaleYProperty, turnsBack ? null : scale, 1, Time);
        Animate(place, TranslateTransform.XProperty, turnsBack ? null : from.X, 0, Time);
        Animate(place, TranslateTransform.YProperty, turnsBack ? null : from.Y, 0, Time);
        CarryFocusRing(element);
    }

    /// <summary>흐려지며 사라지고, 다 사라지면 <paramref name="done"/>을 부른다. 그 전에 다시 나타나면 부르지 않는다.</summary>
    public static void Disappear(UIElement element, Action done, Vector to = default, double scale = 1)
    {
        StopLeaving(element);
        if (!IsOn)
        {
            done();
            return;
        }
        var (size, place) = PartsOf(element, null);
        Animate(element, UIElement.OpacityProperty, null, 0, LeaveTime, Leave);
        Animate(size, ScaleTransform.ScaleXProperty, null, scale, LeaveTime, Leave);
        Animate(size, ScaleTransform.ScaleYProperty, null, scale, LeaveTime, Leave);
        Animate(place, TranslateTransform.XProperty, null, to.X, LeaveTime, Leave);
        Animate(place, TranslateTransform.YProperty, null, to.Y, LeaveTime, Leave);
        CarryFocusRing(element);
        // 애니메이션의 Completed는 화면을 그릴 때만 온다. 화면이 잠겨도 끝나도록 시간을 따로 잰다.
        var timer = new DispatcherTimer { Interval = LeaveTime };
        timer.Tick += (_, _) =>
        {
            StopLeaving(element);
            done();
            Reset(element); // 숨긴 다음에 되돌려야 원래 모습이 잠깐 비치지 않는다.
        };
        Leaving.Add(element, timer);
        timer.Start();
    }

    /// <summary>사라지기를 그만두게 한다. 끝났을 때 부르기로 한 것도 부르지 않는다.</summary>
    public static void StopLeaving(UIElement element)
    {
        if (!Leaving.TryGetValue(element, out var timer))
            return;
        timer.Stop();
        Leaving.Remove(element);
    }

    /// <summary>요소의 지금 모습을 그림으로 떠서 <paramref name="layer"/>에 두고 사라지게 한다. 요소는 부른 뒤에 바로 없애거나 숨겨도 된다.</summary>
    /// <param name="bleed">요소 밖으로 나온 그림자까지 뜨려고 둘레에 더하는 여백.</param>
    public static void LeaveGhost(Canvas layer, FrameworkElement element, double bleed = 0, double scale = 1)
    {
        if (AddGhost(layer, element, bleed) is { } ghost)
            Disappear(ghost, () => layer.Children.Remove(ghost), scale: scale);
    }

    /// <summary>
    /// 보던 화면을 옆으로 밀어내며 새 화면을 들여온다. 두 화면이 맞붙은 채 같은 거리를 같은 빠르기로 움직이므로 겹치지 않는다.
    /// 보던 화면은 그림만 남으므로 이 함수가 바로 숨긴다.
    /// </summary>
    /// <param name="layer">그림을 둘 곳. 두 화면과 같은 자리에 있고, 부모가 넘친 것을 잘라야 한다.</param>
    /// <param name="fromRight">새 화면이 오른쪽에서 들어오는지.</param>
    public static void Push(Canvas layer, FrameworkElement old, FrameworkElement next, bool fromRight)
    {
        // 미는 중에 방향이 바뀌면 지금 자리에서 되돌아간다. 이때 앞서 남긴 그림은 새로 들어올 화면과 같은 자리에 있어 바로 치워도 된다.
        var start = old.RenderTransform is TransformGroup { Children: [_, TranslateTransform now] } ? now.X : 0;
        layer.Children.Clear();
        var ghost = AddGhost(layer, old, 0);
        old.Visibility = Visibility.Collapsed;
        next.Visibility = Visibility.Visible;
        Reset(old);
        if (ghost is null)
        {
            Reset(next);
            return;
        }
        var width = fromRight ? layer.ActualWidth : -layer.ActualWidth;
        var time = Time * 1.3; // 창의 너비만큼 가므로 조금 더 길게 잡는다.
        var leaving = new DoubleAnimation(0, -width - start, time) { EasingFunction = Settle };
        leaving.Completed += (_, _) => layer.Children.Remove(ghost);
        PartsOf(ghost, null).Place.BeginAnimation(TranslateTransform.XProperty, leaving);
        Animate(PartsOf(next, null).Place, TranslateTransform.XProperty, start + width, 0, time);
        CarryFocusRing(next);
    }

    /// <returns>남긴 그림. 움직임이 꺼져 있거나 요소가 보이지 않으면 null.</returns>
    private static Image? AddGhost(Canvas layer, FrameworkElement element, double bleed)
    {
        if (!IsOn || !element.IsVisible || element.ActualWidth == 0 || element.ActualHeight == 0)
            return null;
        var area = new Rect(element.RenderSize);
        area.Inflate(bleed, bleed);
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen())
        {
            // VisualBrush는 요소를 부모 안에 놓인 자리 그대로 그리므로, 떠낼 곳도 부모에서 본 자리로 적는다.
            var placed = element.TransformToAncestor((Visual)VisualTreeHelper.GetParent(element)).TransformBounds(area);
            var look = new VisualBrush(element) { Viewbox = placed, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
            context.DrawRectangle(look, null, new Rect(area.Size));
        }
        var dpi = VisualTreeHelper.GetDpi(element);
        var picture = new RenderTargetBitmap((int)Math.Ceiling(area.Width * dpi.DpiScaleX), (int)Math.Ceiling(area.Height * dpi.DpiScaleY),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
        picture.Render(drawing);
        var ghost = new Image { Source = picture, Stretch = Stretch.None };
        var place = element.TranslatePoint(area.TopLeft, layer);
        Canvas.SetLeft(ghost, place.X);
        Canvas.SetTop(ghost, place.Y);
        layer.Children.Add(ghost);
        return ghost;
    }

    // ───────── 옮겨 가기, 눌리기, 체크 ─────────

    /// <summary>배치가 바뀌어 순간 이동한 요소를 원래 있던 곳에서부터 미끄러져 오게 한다.</summary>
    /// <param name="offset">지금 자리에서 본 원래 자리.</param>
    public static void SlideFrom(UIElement element, double offset)
    {
        Animate(PartsOf(element, null).Place, TranslateTransform.YProperty, offset, 0, Time);
        CarryFocusRing(element);
    }

    /// <summary>지금 보이는 곳에서 <paramref name="offset"/>만큼 떨어진 자리로 비켜난다. 배치는 그대로다.</summary>
    public static void SlideTo(UIElement element, double offset)
    {
        var place = PartsOf(element, null).Place;
        if (IsOn)
            Animate(place, TranslateTransform.YProperty, null, offset, Time);
        else
            place.Y = offset;
    }

    /// <summary>움직임 없이 바로 옮겨 놓는다. 마우스를 따라갈 때와 제자리로 되돌릴 때 쓴다.</summary>
    public static void Place(UIElement element, double offset)
    {
        var place = PartsOf(element, null).Place;
        place.BeginAnimation(TranslateTransform.YProperty, null);
        place.Y = offset;
    }

    /// <summary>줄을 집어 들거나 내려놓는다.</summary>
    public static void Lift(UIElement element, bool isUp)
    {
        if (!IsOn)
            return;
        var size = PartsOf(element, null).Size;
        Animate(size, ScaleTransform.ScaleXProperty, null, isUp ? LiftedScale : 1, Time);
        Animate(size, ScaleTransform.ScaleYProperty, null, isUp ? LiftedScale : 1, Time);
    }

    // 여러 줄을 지나 옮겨 가기. 한 줄은 이어서 가고, 지나친 줄은 그때마다 하나씩 비켜난다.

    private static readonly KeySpline Soft = Frozen(new KeySpline(0.4, 0, 0.3, 1));

    /// <summary>도착할 때는 느려지지만, 화면 밖으로 나갈 때는 느려지지 않는다. 멈출 것처럼 보이다가 사라지면 어색하다.</summary>
    private static readonly KeySpline Arriving = Frozen(new KeySpline(0.35, 0.15, 0.6, 0.95)), Passing = Frozen(new KeySpline(0.35, 0.15, 0.7, 0.7));

    /// <summary>옮겨 간 줄이 내려앉는 데 쓰는 시간. 끝의 5분의 1이지만, 너무 짧으면 한두 프레임에 툭 작아지므로 조금 더 일찍 시작한다.</summary>
    private static TimeSpan LandingTime(TimeSpan travel) => TimeSpan.FromTicks(Math.Max((travel * 0.2).Ticks, Math.Min((travel * 0.5).Ticks, LeastLanding.Ticks)));
    private static readonly TimeSpan LeastLanding = TimeSpan.FromMilliseconds(130);

    /// <summary>
    /// <paramref name="count"/>개의 줄을 모두 지나는 시간. 몇 줄을 지나든 다른 움직임의 2배를 넘지 않는다.
    /// 줄 수만큼 길어지면 버튼이나 창과 따로 노는 것처럼 보인다.
    /// </summary>
    private static TimeSpan TravelTime(int count) => Time * Math.Min(2, 0.5 * count + Overlap);

    /// <summary>한 줄이 비켜나는 시간. 지나는 시간보다 <see cref="Overlap"/>만큼 길어서, 앞뒤 줄의 움직임이 겹쳐 끊겨 보이지 않는다.</summary>
    private static TimeSpan AsideTime(int count) => (TravelTime(count) - Time * Overlap) / count + Time * Overlap;

    private const double Overlap = 0.55;

    /// <summary>떠올라서 다른 줄 <paramref name="count"/>개를 지나 제자리로 간다.</summary>
    /// <param name="from">새 자리에서 본 출발하는 곳.</param>
    /// <param name="to">새 자리에서 본 도착하는 곳. 0이 아니면 화면 밖이고, 다 가면 보이지 않는 채로 제자리에 놓인다.</param>
    /// <returns>내려앉기 시작할 때까지의 시간과, 내려앉는 데 걸리는 시간.</returns>
    public static (TimeSpan Wait, TimeSpan Length) Travel(UIElement element, double from, double to, int count)
    {
        var time = TravelTime(count);
        var leaves = to != 0;
        var glide = leaves ? Passing : Arriving;
        var landing = leaves ? time : time - LandingTime(time);
        var (size, place) = PartsOf(element, null);
        place.BeginAnimation(TranslateTransform.YProperty, Frames((TimeSpan.Zero, from, glide), (time, to, glide), (time, 0, glide)));
        var lift = Frames((TimeSpan.Zero, 1, Soft), (time * 0.12, LiftedScale, Soft), (landing, LiftedScale, Soft), (time, 1, Soft));
        size.BeginAnimation(ScaleTransform.ScaleXProperty, lift);
        size.BeginAnimation(ScaleTransform.ScaleYProperty, lift);
        CarryFocusRing(element, time);
        return (landing, time - landing);
    }

    /// <summary>옮겨 가는 줄이 지나칠 때까지 원래 자리에서 기다렸다가 비켜난다.</summary>
    /// <param name="turn">몇 번째로 지나치는 줄인지. 0부터 센다.</param>
    /// <param name="leaves">지나치는 줄이 화면 밖으로 나가는지.</param>
    public static void StepAside(UIElement element, double offset, int turn, int count, bool leaves)
    {
        var time = TravelTime(count);
        var length = AsideTime(count);
        // 지나치는 줄이 바로 위에 왔을 때 절반쯤 비켜나 있게 한다.
        var start = time * WhenReaching((turn + 0.5) / count, leaves ? Passing : Arriving) - length / 2;
        start = TimeSpan.FromTicks(Math.Clamp(start.Ticks, 0, (time - length).Ticks));
        // BeginTime으로 늦추면 기다리는 동안 새 자리에 먼저 보인다. 그래서 기다리는 것도 움직임에 넣는다.
        PartsOf(element, null).Place.BeginAnimation(TranslateTransform.YProperty,
            Frames((TimeSpan.Zero, offset, Soft), (start, offset, Soft), (start + length, 0, Soft)));
        CarryFocusRing(element, start + length);
    }

    /// <summary>길의 <paramref name="part"/>만큼 갔을 때가 전체 시간의 어디쯤인지. KeySpline은 반대로만 계산해 주므로 반씩 좁혀 찾는다.</summary>
    private static double WhenReaching(double part, KeySpline glide)
    {
        var (low, high) = (0.0, 1.0);
        for (var i = 0; i < 20; i++)
        {
            var middle = (low + high) / 2;
            if (glide.GetSplineProgress(middle) < part)
                low = middle;
            else
                high = middle;
        }
        return low;
    }

    private static DoubleAnimationUsingKeyFrames Frames(params (TimeSpan At, double Value, KeySpline Spline)[] frames)
    {
        var animation = new DoubleAnimationUsingKeyFrames();
        foreach (var (at, value, spline) in frames)
            animation.KeyFrames.Add(new SplineDoubleKeyFrame(value, KeyTime.FromTimeSpan(at), spline));
        return animation;
    }

    /// <summary>지금 보이는 정도에서 <paramref name="to"/>까지 서서히 바꾼다.</summary>
    public static void Fade(UIElement element, double to, TimeSpan time) => Animate(element, UIElement.OpacityProperty, null, to, time);

    /// <summary>미끄러지는 중이면 제자리에서 떨어진 거리.</summary>
    public static double SlidingOffset(UIElement element) =>
        element.RenderTransform is TransformGroup { Children: [_, TranslateTransform place] } ? place.Y : 0;

    /// <summary>살짝 눌렸다가 돌아온다.</summary>
    public static void Dip(UIElement element)
    {
        if (!IsOn)
            return;
        var dip = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        dip.KeyFrames.Add(new EasingDoubleKeyFrame(DipScale, KeyTime.FromTimeSpan(Time * 0.5), Settle));
        dip.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(Time * 1.5), Settle));
        var size = PartsOf(element, null).Size;
        size.BeginAnimation(ScaleTransform.ScaleXProperty, dip);
        size.BeginAnimation(ScaleTransform.ScaleYProperty, dip);
    }

    /// <summary>선을 처음부터 끝까지 그린다. 선만큼 긴 점선 하나를 두고 밀어 넣는 방법이다.</summary>
    /// <param name="length">선의 길이. 점선은 선 굵기의 배수로 재므로 굵기로 나눈다.</param>
    public static void Draw(Shape line, double length)
    {
        if (!IsOn)
            return;
        var dash = length / line.StrokeThickness;
        line.StrokeDashArray = [dash, dash * 2];
        var draw = new DoubleAnimation(dash, 0, Time * 1.2) { EasingFunction = Settle, FillBehavior = FillBehavior.Stop };
        draw.Completed += (_, _) => line.StrokeDashArray = null;
        line.BeginAnimation(Shape.StrokeDashOffsetProperty, draw);
    }

    /// <summary>
    /// 누르고 있는 동안 버튼이 조금 작아진다. 스타일에서 IsPressed에 연결한다.
    /// 버튼이 아니라 그 안의 그림을 줄인다. 버튼을 줄이면 가장자리를 눌렀을 때 마우스가 버튼 밖으로 나간 것이 되어 눌리지 않는다.
    /// </summary>
    public static readonly DependencyProperty IsDownProperty = DependencyProperty.RegisterAttached(
        "IsDown", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnIsDownChanged));

    public static bool GetIsDown(DependencyObject button) => (bool)button.GetValue(IsDownProperty);
    public static void SetIsDown(DependencyObject button, bool value) => button.SetValue(IsDownProperty, value);

    private static void OnIsDownChanged(DependencyObject button, DependencyPropertyChangedEventArgs e)
    {
        var isDown = (bool)e.NewValue;
        if ((isDown && !IsOn) || VisualTreeHelper.GetChildrenCount(button) == 0 || VisualTreeHelper.GetChild(button, 0) is not UIElement face)
            return;
        var size = PartsOf(face, null).Size;
        var (to, time) = isDown ? (PressedScale, PressTime) : (1, Time);
        Animate(size, ScaleTransform.ScaleXProperty, null, to, time);
        Animate(size, ScaleTransform.ScaleYProperty, null, to, time);
    }

    // ───────── 포커스 테두리 ─────────

    /// <summary>요소가 움직이는 창마다 포커스 테두리가 있는 층과, 움직임이 끝나는 시각.</summary>
    private static readonly Dictionary<AdornerLayer, long> Carrying = [];

    /// <summary>
    /// 키보드 포커스의 테두리가 움직이는 요소를 따라가게 한다. 테두리는 요소가 아니라 창 맨 위의 AdornerLayer에 그려지고,
    /// WPF는 배치가 바뀔 때만 자리를 맞춘다. RenderTransform은 배치를 바꾸지 않으므로 그대로 두면 테두리가 어긋난 채 남는다.
    /// </summary>
    /// <param name="time">움직이는 시간. 정하지 않으면 앱에서 흔히 쓰는 가장 긴 시간이다.</param>
    private static void CarryFocusRing(UIElement element, TimeSpan? time = null)
    {
        if (AdornerLayer.GetAdornerLayer(element) is not { } layer)
            return;
        if (Carrying.Count == 0)
            CompositionTarget.Rendering += UpdateFocusRings;
        var until = Environment.TickCount64 + (long)(time ?? Time * 1.3).TotalMilliseconds + 100;
        Carrying[layer] = Math.Max(until, Carrying.GetValueOrDefault(layer)); // 마지막 프레임까지 맞도록 조금 더 따라간다.
    }

    private static void UpdateFocusRings(object? sender, EventArgs e)
    {
        foreach (var (layer, until) in Carrying.ToList())
        {
            layer.Update();
            if (Environment.TickCount64 > until)
                Carrying.Remove(layer);
        }
        if (Carrying.Count == 0)
            CompositionTarget.Rendering -= UpdateFocusRings; // 붙어 있는 동안에는 WPF가 쉬지 않고 화면을 그린다.
    }

    // ───────── 공통 ─────────

    /// <summary>크기와 자리를 따로 움직일 수 있는 변환. 처음 부를 때 만들어 붙인다.</summary>
    private static (ScaleTransform Size, TranslateTransform Place) PartsOf(UIElement element, Point? origin)
    {
        if (element.RenderTransform is not TransformGroup { IsFrozen: false, Children: [ScaleTransform size, TranslateTransform place] })
        {
            (size, place) = (new ScaleTransform(), new TranslateTransform());
            element.RenderTransform = new TransformGroup { Children = [size, place] };
            element.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        if (origin is { } point)
            element.RenderTransformOrigin = point;
        return (size, place);
    }

    private static void Reset(UIElement element)
    {
        element.BeginAnimation(UIElement.OpacityProperty, null);
        if (element.RenderTransform is not TransformGroup { IsFrozen: false, Children: [ScaleTransform size, TranslateTransform place] })
            return;
        size.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        size.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        place.BeginAnimation(TranslateTransform.XProperty, null);
        place.BeginAnimation(TranslateTransform.YProperty, null);
    }

    /// <param name="from">null이면 지금 값에서 이어서 움직인다.</param>
    private static void Animate(IAnimatable target, DependencyProperty property, double? from, double to, TimeSpan time, IEasingFunction? easing = null) =>
        target.BeginAnimation(property, new DoubleAnimation { From = from, To = to, Duration = time, EasingFunction = easing ?? Settle });

    private static T Frozen<T>(T value) where T : Freezable
    {
        value.Freeze();
        return value;
    }
}

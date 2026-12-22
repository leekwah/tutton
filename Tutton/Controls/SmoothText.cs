using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Tutton.Controls;

/// <summary>
/// TextBlock의 글자색을 바꿀 때 부드럽게 넘어가게 한다. Foreground 대신 <c>c:SmoothText.Color</c>에 색을 준다.
/// XAML의 Storyboard로는 할 수 없다. 템플릿 안의 Storyboard는 미리 굳혀 두기 때문에 테마에 따라 바뀌는 색(DynamicResource)을 넣지 못한다.
/// </summary>
public static class SmoothText
{
    private static readonly Duration Time = TimeSpan.FromSeconds(0.15);

    public static readonly DependencyProperty ColorProperty = DependencyProperty.RegisterAttached(
        "Color", typeof(SolidColorBrush), typeof(SmoothText), new FrameworkPropertyMetadata(null, OnColorChanged));

    public static SolidColorBrush? GetColor(TextBlock text) => (SolidColorBrush?)text.GetValue(ColorProperty);
    public static void SetColor(TextBlock text, SolidColorBrush? value) => text.SetValue(ColorProperty, value);

    private static void OnColorChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not TextBlock text || e.NewValue is not SolidColorBrush { Color: var to })
            return;
        // 화면에 처음 나올 때는 바로 그 색이어야 한다.
        if (!text.IsLoaded || text.Foreground is not SolidColorBrush { Color: var from })
        {
            text.Foreground = new SolidColorBrush(to);
            return;
        }
        var brush = new SolidColorBrush(to);
        text.Foreground = brush;
        // Stop: 끝나면 애니메이션을 떼어 내고 위에서 정한 색만 남긴다.
        brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(from, to, Time, FillBehavior.Stop));
    }
}

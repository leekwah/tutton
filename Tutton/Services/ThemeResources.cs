using System.Windows;
using System.Windows.Media;

namespace Tutton.Services;

/// <summary>
/// 테마 파일을 창의 리소스에 덧입힌다. 창마다 테마가 달라도 되도록 앱이 아니라 창에 넣는다. DynamicResource로 가져간 값은 모두 바로 새 값으로 바뀐다.
/// 덧입힌 것에 없는 값은 앱에 있는 Theme.xaml(기본 테마)의 것이 쓰인다.
/// </summary>
public sealed class ThemeResources(ResourceDictionary window)
{
    private ResourceDictionary? _current;

    /// <param name="files">Themes 폴더의 파일 이름. 뒤에 있는 파일이 앞의 값을 덮는다. 비어 있으면 기본 테마다.</param>
    public void Apply(IEnumerable<string> files)
    {
        var theme = new ResourceDictionary();
        foreach (var file in files)
        {
            var values = new ResourceDictionary { Source = new Uri($"/Tutton;component/Themes/{file}.xaml", UriKind.Relative) };
            foreach (var key in values.Keys.Cast<object>().ToList())
                theme[key] = values[key];
        }
        AddBrushes(theme);

        // 새것을 먼저 넣고 헌것을 뺀다. 거꾸로 하면 그 사이에 기본 테마가 한 번 적용된다.
        window.MergedDictionaries.Add(theme);
        if (_current is not null)
            window.MergedDictionaries.Remove(_current);
        _current = theme;
    }

    /// <summary>화면에서 쓰는 것은 Color가 아니라 Brush다. 테마 파일에는 색만 적도록 "TextColor"에서 "TextBrush"를 만들어 준다.</summary>
    private static void AddBrushes(ResourceDictionary theme)
    {
        foreach (var key in theme.Keys.OfType<string>().Where(k => k.EndsWith("Color")).ToList())
        {
            var brush = new SolidColorBrush((Color)theme[key]);
            brush.Freeze();
            theme[key[..^"Color".Length] + "Brush"] = brush;
        }
    }
}

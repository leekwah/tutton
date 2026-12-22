using System.Windows.Markup;
using System.Windows.Media;

namespace Tutton.ViewModels;

/// <summary>
/// 설정에서 고르는 색 조합 하나. 값은 Themes/Theme.xaml의 ColorSets에 있다.
/// 모든 조합이 같은 <see cref="TodoColor.Key"/>를 가지므로, 조합을 바꾸면 할 일은 같은 자리의 새 색이 된다.
/// </summary>
[ContentProperty(nameof(Colors))]
public sealed class ColorSet
{
    /// <summary>data.json에 저장되는 이름.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public List<TodoColor> Colors { get; } = [];

    public TodoColor? Find(string? key) => Colors.FirstOrDefault(c => c.Key == key);
}

/// <summary>할 일 하나에 입히는 색. 띠는 맑은 색, 글자와 체크는 같은 계열의 읽기 좋은 진한 색이다.</summary>
public sealed class TodoColor
{
    /// <summary>
    /// 할 일과 함께 저장되는 자리 이름. 색 값을 저장하면 조합을 바꿀 때 따라 바뀌지 못한다.
    /// 내 색은 반대로 고른 그대로 남아야 하므로 색 값("#5DAFA0")이 곧 이름이다.
    /// </summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public Brush? Line { get; set; }
    public Brush? Text { get; set; }
}

/// <summary>색 고르는 창의 한 칸. Color가 null이면 "색 없음"이거나, IsAdd가 true인 "내 색 추가"다.</summary>
public sealed record ColorChoice(TodoColor? Color, bool IsCurrent = false, bool IsMine = false, bool IsAdd = false)
{
    public string Name => IsAdd ? "내 색 추가" : Color?.Name ?? "색 없음";
}

/// <summary>모아 볼 수 있는 색 하나. Color가 null이면 "전체"다.</summary>
public sealed record ColorFilter(TodoColor? Color)
{
    public string Name => Color?.Name ?? "전체";
}

/// <summary>설정에서 고르는 띠의 굵기.</summary>
public sealed record LineWidthOption(int Width, string Name);

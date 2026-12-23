using System.Windows.Media;

namespace Tutton.ViewModels;

/// <summary>할 일 하나에 입히는 색. 띠는 고른 색 그대로, 글자와 체크는 같은 계열에서 지금 테마의 바탕 위에 잘 읽히는 색이다.</summary>
public sealed class TodoColor
{
    /// <summary>할 일과 함께 저장되는 이름. 색을 고쳐도 바뀌지 않아서, 그 색을 쓰는 할 일이 모두 새 색을 따라간다.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public SolidColorBrush Line { get; set; } = Brushes.Transparent;
    public SolidColorBrush Text { get; set; } = Brushes.Transparent;

    public Color Value => Line.Color;
}

/// <summary>색 고르는 창의 한 칸. Color가 null이면 "색 없음"이거나, IsAdd가 true인 "색 추가"다.</summary>
public sealed record ColorChoice(TodoColor? Color, bool IsCurrent = false, bool IsAdd = false)
{
    public string Name => IsAdd ? "색 추가" : Color?.Name ?? "색 없음";

    /// <summary>마우스를 올려 두면 나오는 설명. 색은 보면 알 수 있으므로 이름 대신 할 수 있는 일을 적는다.</summary>
    public string Hint => Color is null ? Name : "우클릭하면 고치기";
}

/// <summary>모아 볼 수 있는 색 하나. Color가 null이면 "전체"다.</summary>
public sealed record ColorFilter(TodoColor? Color)
{
    public string Name => Color?.Name ?? "전체";
}

/// <summary>설정에서 고르는 띠의 굵기.</summary>
public sealed record LineWidthOption(int Width, string Name);

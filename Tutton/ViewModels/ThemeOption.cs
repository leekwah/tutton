using System.Windows;
using System.Windows.Media;

namespace Tutton.ViewModels;

/// <summary>할 일에 고른 색의 선을 긋는 곳. 줄의 둘레, 줄의 아래, 체크의 둘레.</summary>
public enum LinePlace { Around, Under, Check }

/// <summary>설정에서 고르는 테마. 목록은 Themes/Theme.xaml의 Themes에 있다.</summary>
public sealed class ThemeOption
{
    public const string DarkKey = "dark";

    /// <summary>저장되는 이름. 기본 테마는 비어 있다.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>기본값 위에 덧입힐 Themes 폴더의 파일. 기본 테마는 null.</summary>
    public string? File { get; set; }
    public LinePlace LinePlace { get; set; }
    public bool HasNoteColors { get; set; }

    // 설정의 작은 그림에 쓰는 값
    public Brush? Back { get; set; }
    public Brush? Item { get; set; }
    public CornerRadius Corner { get; set; }
}

/// <summary>포스트잇 테마의 종이 색. 목록은 Themes/Theme.xaml의 NoteColors에 있다.</summary>
public sealed class NoteColor
{
    /// <summary>저장되는 이름. 처음 색은 비어 있다.</summary>
    public string Key { get; set; } = "";
    public string Name { get; set; } = "";
    public string? File { get; set; }
    public Brush? Fill { get; set; }
}

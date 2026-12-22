namespace Tutton.Models;

/// <summary>data.json에 그대로 저장되는 앱의 전체 상태.</summary>
public sealed class AppState
{
    public List<TodoItem> Items { get; set; } = [];

    /// <summary>사용자가 고친 제목. 고친 적이 없으면 null.</summary>
    public string? Title { get; set; }

    /// <summary>사용자가 고친 안내 문구. 고친 적이 없으면 null.</summary>
    public string? InputHint { get; set; }
    public string? EmptyHint { get; set; }

    /// <summary>업데이트로 다시 켜기 직전에 새 할 일 입력칸에 있던 글자. 다시 켜지면 입력칸에 넣고 비운다.</summary>
    public string? Draft { get; set; }

    /// <summary>그림자 여백까지 포함한 창 왼쪽 위의 실제 화면 픽셀 좌표. 저장한 적이 없으면 null.</summary>
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

    /// <summary>그림자 여백까지 포함한 창의 크기. 위치와 달리 배율이 바뀌어도 같은 크기로 보이도록 WPF의 논리 단위다. 저장한 적이 없으면 null.</summary>
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }

    public bool IsPinned { get; set; }

    /// <summary>창이 보이는 동안 작업표시줄에도 아이콘을 둘지. 기본은 트레이에만 둔다.</summary>
    public bool ShowInTaskbar { get; set; }

    /// <summary>X를 누르면 트레이에 남을지(true), 종료할지(false). 아직 고르지 않았으면 null이고 그때 한 번 묻는다.</summary>
    public bool? CloseToTray { get; set; }

    /// <summary>선택한 글꼴의 <c>FontOption.Key</c>. null이면 기본 글꼴.</summary>
    public string? Font { get; set; }

    /// <summary>고른 테마의 <c>ThemeOption.Key</c>. null이면 기본 테마.</summary>
    public string? Theme { get; set; }

    /// <summary>포스트잇 테마의 종이 색. null이면 연노랑.</summary>
    public string? NoteColor { get; set; }

    /// <summary>Windows가 다크 모드일 때 다크 테마로 보일지.</summary>
    public bool FollowWindows { get; set; }

    /// <summary>할 일 색 띠의 굵기(1~3). null이면 보통(2).</summary>
    public int? LineWidth { get; set; }

    /// <summary>창이 비치는 정도(%). 0이면 비치지 않는다.</summary>
    public double Transparency { get; set; }

    /// <summary>할 일에 칠할 수 있는 색. 색 고르는 창에 나오는 순서다. 추가하거나 고치거나 지운 적이 없으면 null이고 기본 색을 쓴다.</summary>
    public List<SavedColor>? Colors { get; set; }

    /// <summary>예전 파일의 "내 색". <see cref="Colors"/>가 null일 때 읽기만 하고, 새로 저장하면 비운다.</summary>
    public List<string>? MyColors { get; set; }
}

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool IsDone { get; set; }

    /// <summary>칠한 색의 <see cref="SavedColor.Key"/>. 색이 없으면 null.</summary>
    public string? Color { get; set; }
}

public sealed class SavedColor
{
    /// <summary>할 일이 색을 가리키는 이름. 기본 색은 red, blue 등이고 추가한 색은 처음 만들 때의 값이다.</summary>
    public string Key { get; set; } = "";

    /// <summary>지금 색("#5DAFA0"). 색을 고치면 이것만 바뀐다.</summary>
    public string Value { get; set; } = "";
}

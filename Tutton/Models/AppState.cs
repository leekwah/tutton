using System.Text.Json.Serialization;

namespace Tutton.Models;

/// <summary>data.json에 그대로 저장되는 앱의 전체 상태.</summary>
public sealed class AppState
{
    /// <summary>할 일 목록들. 목록 하나가 창 하나다. 0.0.1의 파일에는 없고, <c>StateStore</c>가 읽을 때 채운다.</summary>
    public List<ListState> Lists { get; set; } = [];

    /// <summary>사용자가 고친 안내 문구. 고친 적이 없으면 null.</summary>
    public string? InputHint { get; set; }
    public string? EmptyHint { get; set; }

    /// <summary>창이 보이는 동안 작업표시줄에도 아이콘을 둘지. 기본은 트레이에만 둔다.</summary>
    public bool ShowInTaskbar { get; set; }

    /// <summary>화면에 남은 마지막 창의 X를 누르면 트레이에 남을지(true), 종료할지(false). 아직 고르지 않았으면 null이고 그때 한 번 묻는다.</summary>
    public bool? CloseToTray { get; set; }

    /// <summary>숨긴 창을 어디서 다시 여는지 알려 준 적이 있는지. 처음 숨길 때 한 번만 알린다.</summary>
    public bool KnowsTray { get; set; }

    /// <summary>완료한 할 일을 목록의 맨 아래로 보내 보여 줄지.</summary>
    public bool SinkDone { get; set; } = true;

    /// <summary>선택한 글꼴의 <c>FontOption.Key</c>. null이면 기본 글꼴.</summary>
    public string? Font { get; set; }

    /// <summary>Windows가 다크 모드일 때 다크 테마로 보일지.</summary>
    public bool FollowWindows { get; set; }

    /// <summary>할 일 색 띠의 굵기(1~3). null이면 보통(2).</summary>
    public int? LineWidth { get; set; }

    /// <summary>창이 비치는 정도(%). 0이면 비치지 않는다.</summary>
    public double Transparency { get; set; }

    /// <summary>화면이 움직이는 시간(밀리초). 0이면 움직이지 않는다. null이면 기본값이다.</summary>
    public double? MotionTime { get; set; }

    /// <summary>할 일에 칠할 수 있는 색. 색 고르는 창에 나오는 순서다. 추가하거나 고치거나 지운 적이 없으면 null이고 기본 색을 쓴다.</summary>
    public List<SavedColor>? Colors { get; set; }

    /// <summary>예전 파일의 "내 색". <see cref="Colors"/>가 null일 때 읽기만 하고, 새로 저장하면 비운다.</summary>
    public List<string>? MyColors { get; set; }
}

/// <summary>
/// 할 일 목록 하나와 그 창. 창마다 따로 두는 것은 모두 여기에 있다.
/// 0.0.1에서는 이 값들이 <see cref="AppState"/>에 바로 있었다. 그 파일을 읽을 수 있도록 이름을 바꾸지 않는다.
/// </summary>
public sealed class ListState
{
    public List<TodoItem> Items { get; set; } = [];

    /// <summary>사용자가 고친 제목. 고친 적이 없으면 null.</summary>
    public string? Title { get; set; }

    /// <summary>"+"로 만든 뒤 아직 아무것도 적지 않았는지. 이때 X를 누르면 숨기지 않고 없앤다.</summary>
    public bool IsNew { get; set; }

    /// <summary>창을 숨긴 때. 화면에 있으면 null. 모두 숨어 있으면 가장 나중에 숨긴 창을 연다.</summary>
    public DateTime? HiddenAt { get; set; }

    /// <summary>업데이트로 다시 켜기 직전에 새 할 일 입력칸에 있던 글자. 다시 켜지면 입력칸에 넣고 비운다.</summary>
    public string? Draft { get; set; }

    /// <summary>그림자 여백까지 포함한 창 왼쪽 위의 실제 화면 픽셀 좌표. 저장한 적이 없으면 null.</summary>
    public int? WindowX { get; set; }
    public int? WindowY { get; set; }

    /// <summary>그림자 여백까지 포함한 창의 크기. 위치와 달리 배율이 바뀌어도 같은 크기로 보이도록 WPF의 논리 단위다. 저장한 적이 없으면 null.</summary>
    public double? WindowWidth { get; set; }
    public double? WindowHeight { get; set; }

    public bool IsPinned { get; set; }

    /// <summary>고른 테마의 <c>ThemeOption.Key</c>. null이면 기본 테마.</summary>
    public string? Theme { get; set; }

    /// <summary>포스트잇 테마의 종이 색. null이면 연노랑.</summary>
    public string? NoteColor { get; set; }
}

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool IsDone { get; set; }

    /// <summary>칠한 색의 <see cref="SavedColor.Key"/>. 색이 없으면 null.</summary>
    public string? Color { get; set; }

    /// <summary>마감일이나 반복. 정하지 않았으면 null.</summary>
    public Due? Due { get; set; }

    /// <summary>반복하는 할 일을 완료한 날. 다음 반복하는 날이 되면 체크를 푸는 데 쓴다. 그 밖에는 null.</summary>
    public DateOnly? DoneOn { get; set; }

    /// <summary>완료한 순서. 클수록 나중에 완료했다. 완료하지 않았거나 이 값이 없던 때에 완료한 것은 0이다.</summary>
    public int DoneOrder { get; set; }
}

/// <summary>
/// 할 일의 마감일이나 반복. <see cref="Days"/>가 비어 있으면 <see cref="Date"/>까지 한 번 하는 일이고,
/// 있으면 <see cref="Start"/>부터 그 요일마다 하는 일이다. 고칠 때는 새로 만들어 통째로 바꾼다.
/// </summary>
public sealed record Due
{
    public DateOnly? Date { get; init; }

    /// <summary>정하지 않았으면 null. 마감일과 반복에 모두 쓴다.</summary>
    public TimeOnly? Time { get; init; }

    public IReadOnlyList<DayOfWeek> Days { get; init; } = [];
    public DateOnly? Start { get; init; }

    /// <summary>반복이 끝나는 날. 계속하면 null.</summary>
    public DateOnly? End { get; init; }

    [JsonIgnore]
    public bool IsRepeating => Days.Count > 0;

    /// <summary>파일을 직접 고치다가 날짜가 빠졌을 수 있다. 그런 것은 정하지 않은 것으로 본다.</summary>
    [JsonIgnore]
    public bool IsValid => Days is not null && (IsRepeating ? Start : Date) is not null;
}

public sealed class SavedColor
{
    /// <summary>할 일이 색을 가리키는 이름. 기본 색은 red, blue 등이고 추가한 색은 처음 만들 때의 값이다.</summary>
    public string Key { get; set; } = "";

    /// <summary>지금 색("#5DAFA0"). 색을 고치면 이것만 바뀐다.</summary>
    public string Value { get; set; } = "";
}

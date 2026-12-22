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

    /// <summary>고른 색 조합의 <c>ColorSet.Key</c>. null이면 기본 조합.</summary>
    public string? ColorSet { get; set; }

    /// <summary>할 일 색 띠의 굵기(1~3). null이면 보통(2).</summary>
    public int? LineWidth { get; set; }

    /// <summary>사용자가 만든 색("#5DAFA0"). 색 고르는 창에 나오는 순서다. 만든 적이 없으면 null.</summary>
    public List<string>? MyColors { get; set; }
}

public sealed class TodoItem
{
    public string Text { get; set; } = "";
    public bool IsDone { get; set; }

    /// <summary>색의 자리 이름(red, blue 등)이나 내 색의 값("#5DAFA0"). 색이 없으면 null.</summary>
    public string? Color { get; set; }
}

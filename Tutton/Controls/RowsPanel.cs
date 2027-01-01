using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tutton.Controls;

/// <summary>
/// 줄이 들어오거나 빠지면 나머지 줄이 새 자리로 미끄러져 가는 StackPanel.
/// 배치는 한 번에 끝내고, 원래 있던 곳에서 출발한 것처럼 보이게만 한다. 높이를 조금씩 바꾸는 방법과 달리 줄이 많아도 배치를 되풀이하지 않는다.
/// 빠진 줄은 이미 없으므로 여기서 다루지 않는다. 지우기 전에 <see cref="Motion.LeaveGhost"/>로 그림을 남겨 둔다.
/// </summary>
public sealed class RowsPanel : StackPanel
{
    /// <summary>바뀌기 전에 줄마다 화면의 어디에 보였는지. 바뀐 것이 없으면 null.</summary>
    private Dictionary<UIElement, double>? _before;
    private readonly HashSet<UIElement> _known = [];
    private ScrollViewer? _viewer;

    /// <summary>끌고 있는 줄과, 지금 놓으면 들어갈 자리.</summary>
    private UIElement? _dragged;
    private int _target;

    /// <summary>끄는 줄이 들어갈 수 있는 첫 자리와 마지막 자리.</summary>
    private (int First, int Last) _within;

    /// <summary>다음 배치가 끝나면 다른 줄을 차례로 지나갈 줄들. 없으면 null.</summary>
    private HashSet<UIElement>? _travelers;
    private Action<UIElement, TimeSpan, TimeSpan>? _started;

    /// <summary>떠오른 줄의 그림자까지 화면 밖으로 나가는 거리.</summary>
    private const double TravelMargin = 16;

    protected override void OnVisualChildrenChanged(DependencyObject? added, DependencyObject? removed)
    {
        base.OnVisualChildrenChanged(added, removed);
        Watch(removed);
    }

    /// <summary>줄의 자리를 기억해 두고, 다음 배치가 끝나면 거기에서부터 미끄러지게 한다.</summary>
    private void Watch(DependencyObject? removed = null)
    {
        // 창이 처음 뜰 때 채워지는 줄은 창과 함께 나타나므로 따로 움직이지 않는다.
        if (_before is not null || !IsLoaded || !IsVisible || !Motion.IsOn)
            return;
        // 새로 들어온 줄은 _known에 없고, 방금 빠진 줄은 이미 화면에서 떨어져서 자리를 물을 수 없다.
        _before = _known.Where(row => row != removed && VisualTreeHelper.GetParent(row) == this).ToDictionary(row => row, TopOf);
        LayoutUpdated += OnLayoutUpdated;
    }

    protected override Size ArrangeOverride(Size arrangeSize)
    {
        var size = base.ArrangeOverride(arrangeSize);
        if (_before is null)
            Remember();
        return size;
    }

    /// <summary>배치가 모두 끝난 뒤라서 스크롤 위치까지 새 값이고, 아직 그리기 전이라서 줄이 새 자리에 먼저 비치지 않는다.</summary>
    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (!IsArrangeValid)
            return;
        LayoutUpdated -= OnLayoutUpdated;
        var before = _before!;
        _before = null;
        var hadRows = _known.Count > 0;
        Remember();
        // 모아 보기를 바꾸면 줄이 모두 새로 만들어진다. 목록이 통째로 바뀐 것이므로 움직이지 않는다.
        if (hadRows && !Children.Cast<UIElement>().Any(before.ContainsKey))
            return;
        if (_travelers is { } travelers)
        {
            _travelers = null;
            Travel(travelers, before);
            return;
        }
        foreach (UIElement row in Children)
        {
            var isNew = !before.TryGetValue(row, out var from);
            var to = TopOf(row) - (isNew ? 0 : Motion.SlidingOffset(row));
            if (!IsNearView(to, row) && (isNew || !IsNearView(from, row)))
                continue;
            if (isNew)
                Motion.Appear(row, new Vector(0, -Motion.Far), Motion.Small);
            else if (Math.Abs(from - to) > 0.5)
                Motion.SlideFrom(row, from - to);
        }
    }

    // ───────── 다른 줄을 지나 옮겨 가기 ─────────

    /// <summary>이어서 목록을 바꾸면 <paramref name="rows"/>가 떠올라 다른 줄을 지나 새 자리로 가고, 지나친 줄은 그때마다 차례로 비켜난다.</summary>
    /// <param name="started">떠난 줄마다 부른다. 시간은 내려앉기 시작할 때까지 남은 시간과, 내려앉는 데 걸리는 시간이다. 보이지 않거나 움직임을 껐으면 부르지 않는다.</param>
    public void BeginTravel(IEnumerable<UIElement> rows, Action<UIElement, TimeSpan, TimeSpan> started)
    {
        Watch();
        if (_before is null)
            return;
        _travelers = [.. rows];
        _started = started;
        foreach (var row in _travelers)
            SetZIndex(row, 1);
        InvalidateArrange(); // 자리가 그대로여도 배치가 한 번 지나가야 _before를 비운다.
    }

    private void Travel(HashSet<UIElement> travelers, Dictionary<UIElement, double> before)
    {
        List<(UIElement Row, double Offset, double To)> moved = [];
        foreach (UIElement row in Children)
        {
            if (!before.TryGetValue(row, out var from))
                continue;
            var to = TopOf(row) - Motion.SlidingOffset(row);
            // 화면 밖에서 밖으로 가더라도 사이에 화면을 지나가면 보인다.
            var isSeen = Math.Max(from, to) + row.RenderSize.Height > 0 && Math.Min(from, to) < Viewer.ViewportHeight;
            if (isSeen && Math.Abs(from - to) > 0.5)
                moved.Add((row, from - to, to));
            else
            {
                Motion.Place(row, 0);
                SetZIndex(row, 0);
            }
        }
        // 내려가는 줄은 위에서부터, 올라가는 줄은 아래에서부터 다른 줄을 지나친다.
        List<(UIElement Row, double Offset, double To)> passed = [.. moved.Where(m => !travelers.Contains(m.Row)).OrderBy(m => m.To)];
        var rising = passed.Where(m => m.Offset > 0).ToList();
        var sinking = passed.Where(m => m.Offset < 0).Reverse().ToList();
        var count = Math.Max(1, Math.Max(rising.Count, sinking.Count));
        var (leavesDown, leavesUp) = (false, false);
        foreach (var (row, offset, to) in moved.Where(m => travelers.Contains(m.Row)))
        {
            // 화면 밖의 먼 자리까지 같은 시간에 가면 순식간에 사라져 버린다. 화면 바로 바깥까지만 가는 것으로 보여 준다.
            var (top, bottom) = (-row.RenderSize.Height - TravelMargin, Viewer.ViewportHeight + TravelMargin);
            leavesDown |= to > bottom;
            leavesUp |= to < top;
            var (wait, length) = Motion.Travel(row, Math.Clamp(to + offset, top, bottom) - to, Math.Clamp(to, top, bottom) - to, count);
            _started?.Invoke(row, wait, length);
        }
        foreach (var (turn, row) in rising.Index())
            Motion.StepAside(row.Row, row.Offset, turn, count, leavesDown);
        foreach (var (turn, row) in sinking.Index())
            Motion.StepAside(row.Row, row.Offset, turn, count, leavesUp);
    }

    // ───────── 끌어서 옮기기 ─────────

    // 끄는 동안에는 목록을 바꾸지 않는다. 다른 줄이 비켜난 것처럼 보이게만 하고, 놓을 때 한 번만 옮긴다.
    // 그래서 그만두면 되돌릴 것도 저장할 것도 없다.

    /// <param name="within">줄이 들어갈 수 있는 첫 자리와 마지막 자리.</param>
    public void BeginDrag(UIElement row, (int First, int Last) within)
    {
        _dragged = row;
        _within = within;
        _target = Children.IndexOf(row);
        SetZIndex(row, 1);
        Motion.Lift(row, true);
    }

    /// <param name="top">끄는 줄의 위쪽 끝을 둘 곳. 스크롤 화면의 위쪽에서 잰다.</param>
    public void Drag(double top)
    {
        if (_dragged is not { } row || !Children.Contains(row))
            return;
        top -= TranslatePoint(new Point(), Viewer).Y;
        Motion.Place(row, top - VisualTreeHelper.GetOffset(row).Y);

        // 끄는 줄을 뺀 나머지를 차례로 쌓아 보며, 끄는 줄과 가장 가까운 틈을 찾는다. 줄마다 높이가 달라도 맞는다.
        List<UIElement> others = [.. Children.Cast<UIElement>().Where(other => other != row)];
        var (target, gap, nearest) = (-1, 0.0, double.PositiveInfinity);
        for (var i = 0; i <= others.Count; i++)
        {
            if (i >= _within.First && i <= _within.Last && Math.Abs(top - gap) < nearest)
                (target, nearest) = (i, Math.Abs(top - gap));
            if (i < others.Count)
                gap += others[i].RenderSize.Height;
        }
        if (target == _target)
            return;
        _target = target;
        var from = Children.IndexOf(row);
        for (var i = 0; i < others.Count; i++)
        {
            // i는 끄는 줄을 뺀 번호다. 원래 끄는 줄의 뒤였는데 이제 앞이면 올라가고, 반대면 내려간다.
            var shift = i >= from && i < target ? -row.RenderSize.Height : i < from && i >= target ? row.RenderSize.Height : 0;
            Motion.SlideTo(others[i], shift);
        }
    }

    /// <summary>
    /// 줄을 놓고, 들어갈 자리를 돌려준다. 부른 쪽이 이어서 목록을 그렇게 바꾸면 모든 줄이 지금 보이는 곳에서 새 자리로 미끄러진다.
    /// 목록을 바꾸지 않으면 원래 자리로 돌아간다.
    /// </summary>
    public int EndDrag()
    {
        if (_dragged is not { } row)
            return -1;
        _dragged = null;
        Watch();
        foreach (UIElement child in Children)
            Motion.Place(child, 0);
        Motion.Lift(row, false);
        InvalidateArrange(); // 자리가 그대로여도 배치가 한 번 지나가야 미끄러지기 시작한다.
        return _target;
    }

    private void Remember()
    {
        _known.Clear();
        _known.UnionWith(Children.Cast<UIElement>());
    }

    /// <summary>스크롤 화면의 위쪽에서 잰, 지금 눈에 보이는 줄의 위쪽 끝. 미끄러지는 중이면 그만큼 더해진다.</summary>
    private double TopOf(UIElement row) =>
        TranslatePoint(new Point(), Viewer).Y + VisualTreeHelper.GetOffset(row).Y + Motion.SlidingOffset(row);

    private bool IsNearView(double top, UIElement row) => top + row.RenderSize.Height > 0 && top < Viewer.ActualHeight;

    private ScrollViewer Viewer => _viewer ??= FindViewer();

    private ScrollViewer FindViewer()
    {
        DependencyObject? parent = this;
        while (parent is not (null or ScrollViewer))
            parent = VisualTreeHelper.GetParent(parent);
        return parent as ScrollViewer ?? throw new InvalidOperationException("RowsPanel은 ScrollViewer 안에 두어야 한다.");
    }
}

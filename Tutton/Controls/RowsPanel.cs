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

    protected override void OnVisualChildrenChanged(DependencyObject? added, DependencyObject? removed)
    {
        base.OnVisualChildrenChanged(added, removed);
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

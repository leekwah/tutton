using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>목록 하나의 할 일 데이터와 명령. 창이나 컨트롤은 알지 못한다.</summary>
public sealed class MainViewModel : ObservableObject
{
    public const string DefaultTitle = "할 일";

    private readonly StateStore _store;
    private readonly Stack<UndoStep> _undoSteps = new();

    /// <summary><see cref="Items"/>를 화면에 보이는 순서로 늘어놓은 것. 완료해서 내려간 할 일이 뒤에 모여 있다.</summary>
    private readonly ObservableCollection<TodoItemViewModel> _arranged = [];
    private string _title;
    private bool _isPinned;
    private IReadOnlyList<ColorFilter> _filters = [];
    private string? _filterKey;
    private bool _isFilterOpen;
    private int _undoOffers;
    private bool _isRenewing;

    /// <param name="state">이 목록이 저장되는 곳. <paramref name="store"/>의 상태 안에 들어 있어야 한다.</param>
    public MainViewModel(StateStore store, ListState state, TodoLists lists, SettingsViewModel settings, ColorList colors)
    {
        _store = store;
        State = state;
        Lists = lists;
        Settings = settings;
        Look = new LookViewModel(store, state, settings);
        Palette = new ColorPalette(colors);
        ColorMaker = new ColorMakerViewModel(Palette);
        DueEditor = new DueEditorViewModel();
        _title = string.IsNullOrWhiteSpace(state.Title) ? DefaultTitle : state.Title;
        _isPinned = state.IsPinned;

        foreach (var item in state.Items)
            Items.Add(Track(new TodoItemViewModel(item.Text, item.IsDone, item.Color)
            {
                Due = item.Due is { IsValid: true } due ? due : null,
                DoneOn = item.DoneOn,
                DoneOrder = item.DoneOrder,
            }));
        // 완료한 순서를 적지 않던 때의 할 일은 모두 0이다. 원래 순서대로 번호를 붙여 둔다. OrderBy는 값이 같으면 순서를 지킨다.
        foreach (var (index, item) in Items.Where(i => i.IsDone).OrderBy(i => i.DoneOrder).ToList().Index())
            item.DoneOrder = index + 1;
        Arrange();
        settings.PropertyChanged += OnSettingChanged;

        Palette.Changed += () =>
        {
            foreach (var item in Items)
                ApplyColor(item);
            UpdateFilters();
        };
        VisibleItems = new ListCollectionView(_arranged);
        UpdateFilters();

        AddCommand = new RelayCommand<string>(Add);
        DeleteCommand = new RelayCommand<TodoItemViewModel>(Delete);
    }

    /// <summary>모든 할 일. 완료해도 자리가 바뀌지 않으므로, 반복하는 할 일이 풀리거나 설정을 끄면 돌아갈 원래 순서가 여기에 남아 있다.</summary>
    public ObservableCollection<TodoItemViewModel> Items { get; } = [];

    /// <summary>화면에 보이는 할 일. 완료한 것은 아래에 있고, 색깔별로 모아 보는 중이면 그 색만 걸러 낸다.</summary>
    public ListCollectionView VisibleItems { get; }

    /// <summary>보이는 할 일 중 완료한 것의 수. 0이면 한꺼번에 지우는 버튼이 보이지 않는다.</summary>
    public int DoneCount => Items.Count(i => i.IsDone && IsVisible(i));

    /// <summary>저장되는 값. 창이 자기 위치와 크기를 여기에 적는다.</summary>
    public ListState State { get; }

    /// <summary>이 목록을 포함한 모든 목록.</summary>
    public TodoLists Lists { get; }

    /// <summary>모든 창이 함께 쓰는 설정.</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>이 창의 테마.</summary>
    public LookViewModel Look { get; }

    public ColorPalette Palette { get; }

    /// <summary>색을 만들거나 고치는 창의 값.</summary>
    public ColorMakerViewModel ColorMaker { get; }

    /// <summary>마감일과 반복을 정하는 창의 값.</summary>
    public DueEditorViewModel DueEditor { get; }

    /// <summary>할 일을 지우기 직전에 알린다. 아직 화면에 있을 때 마지막 모습을 남길 수 있다.</summary>
    public event Action<IReadOnlyList<TodoItemViewModel>>? Removing;

    /// <summary>체크가 바뀌어 줄의 자리도 바뀌어야 한다. 알맞은 때에 <see cref="Arrange"/>를 부른다.</summary>
    public event Action? ArrangeNeeded;

    public ICommand AddCommand { get; }
    public ICommand DeleteCommand { get; }

    /// <summary>창 위쪽의 제목. 비우면 기본 제목으로 돌아간다.</summary>
    public string Title
    {
        get => _title;
        set
        {
            var title = value.Trim();
            if (title.Length == 0)
                title = DefaultTitle;
            if (Set(ref _title, title))
                _store.Update(_ =>
                {
                    State.Title = title == DefaultTitle ? null : title;
                    State.IsNew = false;
                });
        }
    }

    public bool IsPinned
    {
        get => _isPinned;
        set
        {
            if (Set(ref _isPinned, value))
                _store.Update(_ => State.IsPinned = value);
        }
    }

    /// <summary>창이 화면에 있는지. 숨긴 창은 트레이 메뉴에서 다시 연다.</summary>
    public bool IsOpen
    {
        get => State.HiddenAt is null;
        set
        {
            if (value == IsOpen)
                return;
            _store.Update(_ => State.HiddenAt = value ? null : DateTime.UtcNow);
            UndoOffers = 0;
            OnPropertyChanged();
        }
    }

    /// <summary>목록이 지워졌다. 함께 쓰는 설정과 색이 이 목록을 붙들고 있지 않게 한다.</summary>
    public void Detach()
    {
        Settings.PropertyChanged -= OnSettingChanged;
        Look.Detach();
        Palette.Detach();
    }

    /// <summary>완료한 뒤로 반복하는 날이 다시 온 할 일의 체크를 푼다. 켤 때와 날짜가 바뀔 때 부른다.</summary>
    public void Renew(DateOnly today)
    {
        var offers = UndoOffers;
        _isRenewing = true; // 날마다 하는 일이 풀릴 때마다 맨 위로 몰리지 않도록 원래 자리로 돌려보낸다.
        foreach (var item in Items.Where(i => i.IsDone && i.Due is { } due && DueDates.ComesBack(due, i.DoneOn ?? today, today)).ToList())
            item.IsDone = false;
        _isRenewing = false;
        UndoOffers = offers; // 사용자가 한 일이 아니므로 "삭제 취소"를 그대로 둔다.
    }

    // ───────── 완료한 할 일을 아래로 ─────────

    private bool ShouldSink(TodoItemViewModel item) => item.IsDone && Settings.SinksDone;

    /// <summary><see cref="Arrange"/>를 부르면 위아래로 자리를 옮길 할 일.</summary>
    public IReadOnlyList<TodoItemViewModel> Unsettled => [.. Items.Where(i => i.IsSunk != ShouldSink(i))];

    /// <summary>완료한 할 일은 아래로 내리고, 체크를 푼 할 일은 <see cref="Items"/>에 있는 자리로 올린다.</summary>
    public void Arrange()
    {
        foreach (var item in Items)
            item.IsSunk = ShouldSink(item);
        UpdateArranged();
    }

    /// <summary><see cref="_arranged"/>를 새로 만들지 않고 달라진 것만 옮긴다. 그래야 화면의 줄이 그대로 남아 미끄러질 수 있다.</summary>
    private void UpdateArranged()
    {
        List<TodoItemViewModel> wanted = [.. Items.Where(i => !i.IsSunk), .. Items.Where(i => i.IsSunk).OrderBy(i => i.DoneOrder)];
        for (var i = _arranged.Count - 1; i >= 0; i--)
        {
            if (!wanted.Contains(_arranged[i]))
                _arranged.RemoveAt(i);
        }
        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < _arranged.Count && _arranged[i] == wanted[i])
                continue;
            var now = _arranged.IndexOf(wanted[i]);
            if (now < 0)
                _arranged.Insert(i, wanted[i]);
            else if (now == i + 1 && _arranged.Count == wanted.Count)
                _arranged.Move(i, wanted.IndexOf(_arranged[i])); // 한 줄이 내려간 것이다. 나머지를 하나씩 올리는 대신 그 줄만 옮긴다.
            else
                _arranged.Move(now, i);
        }
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SettingsViewModel.SinksDone))
            ArrangeNeeded?.Invoke();
    }

    // ───────── 색깔별로 모아 보기 ─────────

    /// <summary>"전체"와 지금 쓰는 색들.</summary>
    public IReadOnlyList<ColorFilter> Filters
    {
        get => _filters;
        private set => Set(ref _filters, value);
    }

    /// <summary>색이 있는 할 일이 하나라도 있는지. 없으면 모아 보기 버튼도 필요 없다.</summary>
    public bool HasFilters => _filters.Count > 1;

    /// <summary>색을 고르는 줄이 펼쳐져 있는지. 접으면 전체 보기로 돌아가서, 걸러 보는 중인 것을 모르고 지나치지 않는다.</summary>
    public bool IsFilterOpen
    {
        get => _isFilterOpen;
        set
        {
            if (Set(ref _isFilterOpen, value) && !value)
                ShowOnly(null);
        }
    }

    public ColorFilter SelectedFilter
    {
        get => _filters.First(f => f.Color?.Key == _filterKey);
        set
        {
            // 목록이 바뀌는 동안 ListBox가 null을 보낼 수 있다.
            if (value is not null)
                ShowOnly(value.Color?.Key);
        }
    }

    private bool IsVisible(TodoItemViewModel item) => _filterKey is null || item.Color?.Key == _filterKey;

    private void ShowOnly(string? colorKey)
    {
        if (colorKey == _filterKey)
            return;
        _filterKey = colorKey;
        VisibleItems.Filter = colorKey is null ? null : i => IsVisible((TodoItemViewModel)i);
        OnPropertyChanged(nameof(SelectedFilter));
        OnPropertyChanged(nameof(DoneCount));
    }

    /// <summary>지금 쓰는 색을 다시 모은다. 보고 있던 색의 할 일이 모두 없어졌으면 전체 보기로 돌아간다.</summary>
    private void UpdateFilters()
    {
        var used = Items.Select(i => i.Color).ToHashSet();
        // 색 고르는 창과 같은 순서로 놓는다.
        List<ColorFilter> filters = [new(null), .. Palette.Colors.Where(used.Contains).Select(c => new ColorFilter(c))];
        if (filters.SequenceEqual(_filters))
            return;
        if (filters.All(f => f.Color?.Key != _filterKey))
            ShowOnly(null);
        Filters = filters;
        OnPropertyChanged(nameof(SelectedFilter)); // 새 목록에서 선택 표시를 맞춘다.
        OnPropertyChanged(nameof(HasFilters));
        if (!HasFilters)
            IsFilterOpen = false;
    }

    // ───────── 추가, 삭제, 되돌리기 ─────────

    /// <summary>모아 보는 중에 추가하면 그 색으로 만든다. 색이 없으면 추가하자마자 걸러져서 사라진 것처럼 보인다.</summary>
    private void Add(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return;
        Items.Insert(0, Track(new TodoItemViewModel(text, colorKey: _filterKey)));
        // 맨 위에 하나가 들어가 모두 한 칸씩 밀렸으므로, 지운 것들이 돌아갈 자리도 함께 민다.
        foreach (var deletion in _undoSteps.OfType<Deletion>())
            deletion.Shift++;
        UndoOffers = 0;
        OnItemsChanged();
    }

    /// <summary>
    /// 할 일을 보이는 줄 중 다른 자리로 옮긴다. 번호는 모두 보이는 순서다.
    /// 모아 보는 중이면 보이는 줄끼리만 자리를 바꾸고, 걸러져 안 보이는 할 일은 제자리에 둔다.
    /// 아래로 내려간 것과 아닌 것은 서로 섞이지 않는다. <see cref="RowsToMoveWithin"/>을 벗어난 자리면 아무 일도 하지 않는다.
    /// </summary>
    public void Move(int from, int to)
    {
        var (first, last) = RowsToMoveWithin(from);
        if (from == to || to < first || to > last)
            return;
        var isSunk = ((TodoItemViewModel)VisibleItems.GetItemAt(from)).IsSunk;
        // 내려간 것은 완료한 순서를, 나머지는 원래 순서를 바꾼다.
        var order = isSunk ? [.. _arranged.Where(i => i.IsSunk)] : Items;
        List<int> places = [.. order.Index().Where(row => row.Item.IsSunk == isSunk && IsVisible(row.Item)).Select(row => row.Index)];
        var step = Math.Sign(to - from);
        for (var row = from - first; row != to - first; row += step)
            Swap(order, Math.Min(places[row], places[row + step]), Math.Max(places[row], places[row + step]));
        if (isSunk)
        {
            foreach (var (index, item) in order.Index())
                item.DoneOrder = index + 1;
        }
        UndoOffers = 0;
        OnItemsChanged();
    }

    /// <summary>그 줄을 옮길 수 있는 첫 줄과 마지막 줄. 완료해서 내려간 것은 내려간 것끼리, 나머지는 나머지끼리만 옮긴다.</summary>
    public (int First, int Last) RowsToMoveWithin(int row)
    {
        var standing = Items.Count(i => !i.IsSunk && IsVisible(i));
        return row < standing ? (0, standing - 1) : (standing, VisibleItems.Count - 1);
    }

    private static void Swap(ObservableCollection<TodoItemViewModel> order, int first, int second)
    {
        order.Move(first, second);
        if (second - first > 1)
            order.Move(second - 1, first); // 사이에 숨은 할 일이 있다. 뒤의 것도 앞으로 보내야 숨은 것이 제자리에 남는다.
    }

    private void Delete(TodoItemViewModel item) => Delete(i => i == item);

    /// <summary>보이는 할 일 중 완료한 것을 모두 지운다. 되돌리면 한꺼번에 돌아온다.</summary>
    public void DeleteDone() => Delete(i => i.IsDone && IsVisible(i));

    private void Delete(Func<TodoItemViewModel, bool> match)
    {
        List<(int Index, TodoItemViewModel Item)> deleted = [.. Items.Index().Where(row => match(row.Item))];
        if (deleted.Count == 0)
            return;
        Removing?.Invoke([.. deleted.Select(row => row.Item)]);
        // 앞에서부터 지우면 뒤의 번호가 당겨지므로 뒤에서부터 지운다.
        foreach (var (index, item) in Enumerable.Reverse(deleted))
        {
            item.PropertyChanged -= OnItemChanged;
            Items.RemoveAt(index);
        }
        AddUndoStep(new Deletion(deleted));
        OnItemsChanged();
    }

    /// <summary>색을 목록에서 지운다. 그 색을 쓰던 할 일은 다른 창의 것까지 색만 없어지고 남는다. 되돌리면 색과 칠한 것이 함께 돌아온다.</summary>
    public void DeleteColor(TodoColor color)
    {
        var painted = Lists.Items.Select(list => (list, list.Items.Where(i => i.ColorKey == color.Key).ToList())).ToList();
        foreach (var (list, items) in painted)
            list.Repaint(items, null);
        AddUndoStep(new ColorDeletion(color, Palette.Remove(color), painted));
    }

    /// <summary>
    /// "삭제 취소" 버튼으로 되돌릴 수 있는 횟수. 0이면 버튼이 보이지 않는다.
    /// 방금 지운 것만 센다. 할 일을 추가하거나 고치거나 옮기거나 체크하면, 또는 창을 숨기면 0이 된다.
    /// 오래전에 지운 것까지 버튼으로 되살아나면 놀랄 수 있기 때문이다. Ctrl+Z는 끝까지 되돌린다.
    /// </summary>
    public int UndoOffers
    {
        get => _undoOffers;
        private set => Set(ref _undoOffers, value);
    }

    private void AddUndoStep(UndoStep step)
    {
        _undoSteps.Push(step);
        UndoOffers++;
    }

    /// <summary>다음에 되돌릴 것이 색인지. 색 고르는 창에서는 색만 되돌린다.</summary>
    public bool UndoesColor => _undoSteps.TryPeek(out var step) && step is ColorDeletion;

    /// <summary>
    /// 마지막으로 지운 할 일이나 색을 되살리고, 돌아온 할 일이 보이는 줄 중 몇 번째인지 돌려준다. 그런 할 일이 없으면 null.
    /// 돌아온 것이 걸러져 보이지 않으면 전체 보기로 돌아간다.
    /// </summary>
    public int? UndoDelete()
    {
        if (!_undoSteps.TryPop(out var step))
            return null;
        UndoOffers = Math.Max(0, UndoOffers - 1);
        return step switch
        {
            Deletion deletion => Undo(deletion),
            ColorDeletion deletion => Undo(deletion),
            _ => null,
        };
    }

    private int? Undo(ColorDeletion deletion)
    {
        if (Palette.Find(deletion.Color.Key) is null) // 그사이 "기본 색 되돌리기"로 이미 돌아왔을 수 있다.
            Palette.Insert(deletion.Index, deletion.Color);
        int? row = null;
        foreach (var (list, items) in deletion.Painted.Where(p => Lists.Items.Contains(p.List)))
        {
            var first = list.PaintAgain(items, deletion.Color.Key);
            if (list == this)
                row = first;
        }
        return row;
    }

    /// <summary>색이 돌아온 할 일을 다시 칠하고, 그 첫 번째가 보이는 줄 중 몇 번째인지 돌려준다. 칠할 것이 없으면 null.</summary>
    private int? PaintAgain(List<TodoItemViewModel> items, string colorKey)
    {
        // 그사이 지웠거나 다른 색을 칠한 할 일은 그대로 둔다.
        List<TodoItemViewModel> painted = [.. items.Where(i => i.ColorKey is null && Items.Contains(i))];
        if (painted.Count == 0)
            return null;
        if (!painted.All(IsVisible))
            ShowOnly(null);
        Repaint(painted, colorKey);
        return VisibleItems.IndexOf(painted[0]);
    }

    /// <summary>여러 할 일의 색을 바꾸고 한 번만 저장한다.</summary>
    private void Repaint(List<TodoItemViewModel> items, string? colorKey)
    {
        foreach (var item in items)
        {
            item.PropertyChanged -= OnItemChanged;
            item.ColorKey = colorKey;
            Track(item);
        }
        if (items.Count > 0)
            OnItemsChanged();
    }

    private int Undo(Deletion deletion)
    {
        // 작은 번호부터 넣어야 다음 번호가 지우기 전의 자리와 맞는다.
        foreach (var (index, item) in deletion.Rows)
            Items.Insert(index + deletion.Shift, Track(item));
        if (!deletion.Rows.All(row => IsVisible(row.Item)))
            ShowOnly(null);
        OnItemsChanged();
        return VisibleItems.IndexOf(deletion.Rows[0].Item);
    }

    private TodoItemViewModel Track(TodoItemViewModel item)
    {
        ApplyColor(item);
        item.PropertyChanged += OnItemChanged;
        return item;
    }

    private void ApplyColor(TodoItemViewModel item) => item.Color = Palette.Find(item.ColorKey);

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TodoItemViewModel.ColorKey))
        {
            ApplyColor((TodoItemViewModel)sender!);
            if (_filterKey is not null)
                VisibleItems.Refresh(); // 목록은 항목이 드나드는 것만 알아채므로, 색이 바뀐 것은 직접 알린다.
        }
        if (e.PropertyName is nameof(TodoItemViewModel.IsDone) or nameof(TodoItemViewModel.Due))
        {
            var item = (TodoItemViewModel)sender!;
            item.DoneOn = item is { IsDone: true, IsRepeating: true } ? DateOnly.FromDateTime(DateTime.Now) : null;
        }
        if (e.PropertyName == nameof(TodoItemViewModel.IsDone))
        {
            var item = (TodoItemViewModel)sender!;
            // 체크를 풀어도 올라갈 때까지는 아래의 자리를 지켜야 하므로 순서를 지우지 않는다. 그 전에 다시 체크하면 그 자리에 그대로 남는다.
            if (item is { IsDone: true, IsSunk: false })
                item.DoneOrder = Items.Max(i => i.DoneOrder) + 1;
            // 아래에 있던 것의 체크를 직접 풀면 다시 할 일이 된 것이므로, 새로 추가한 것처럼 맨 위에 둔다.
            if (item is { IsDone: false, IsSunk: true } && !_isRenewing)
                Items.Move(Items.IndexOf(item), 0);
            ArrangeNeeded?.Invoke();
        }
        // Color처럼 저장된 값에서 계산되는 것이 바뀔 때는 저장하지 않는다.
        if (e.PropertyName is nameof(TodoItemViewModel.Text) or nameof(TodoItemViewModel.IsDone)
            or nameof(TodoItemViewModel.ColorKey) or nameof(TodoItemViewModel.Due))
        {
            UndoOffers = 0;
            OnItemsChanged();
        }
    }

    private void OnItemsChanged()
    {
        UpdateArranged();
        UpdateFilters();
        OnPropertyChanged(nameof(DoneCount));
        _store.Update(_ =>
        {
            State.Items = [.. Items.Select(i => new TodoItem { Text = i.Text, IsDone = i.IsDone, Color = i.ColorKey, Due = i.Due, DoneOn = i.DoneOn, DoneOrder = i.IsDone ? i.DoneOrder : 0 })];
            State.IsNew = false;
        });
    }

    /// <summary>Ctrl+Z 한 번으로 되돌릴 것. 앱을 끄면 사라진다.</summary>
    private abstract class UndoStep;

    /// <summary>지운 색과 있던 자리, 창마다 그 색을 쓰던 할 일들.</summary>
    private sealed class ColorDeletion(TodoColor color, int index, List<(MainViewModel List, List<TodoItemViewModel> Items)> painted) : UndoStep
    {
        public TodoColor Color { get; } = color;
        public int Index { get; } = index;
        public List<(MainViewModel List, List<TodoItemViewModel> Items)> Painted { get; } = painted;
    }

    /// <summary>한 번에 지운 할 일들과 지우기 전의 자리.</summary>
    private sealed class Deletion(List<(int Index, TodoItemViewModel Item)> rows) : UndoStep
    {
        public List<(int Index, TodoItemViewModel Item)> Rows { get; } = rows;

        /// <summary>지운 뒤에 새로 추가한 할 일의 수.</summary>
        public int Shift { get; set; }
    }
}

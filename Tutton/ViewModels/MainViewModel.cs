using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Input;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>할 일 데이터와 명령. 창이나 컨트롤은 알지 못한다.</summary>
public sealed class MainViewModel : ObservableObject
{
    private const string DefaultTitle = "할 일";

    private readonly StateStore _store;
    private readonly FontCatalog _fontCatalog;
    private readonly Stack<UndoStep> _undoSteps = new();
    private string _title;
    private bool _isPinned;
    private FontOption _selectedFont;
    private IReadOnlyList<FontOption> _fonts = [];
    private IReadOnlyList<ColorFilter> _filters = [];
    private string? _filterKey;
    private bool _isFilterOpen;
    private int _undoOffers;

    public MainViewModel(StateStore store, FontCatalog fontCatalog, SettingsViewModel settings, ColorPalette palette)
    {
        _store = store;
        _fontCatalog = fontCatalog;
        Settings = settings;
        Palette = palette;
        ColorMaker = new ColorMakerViewModel(palette);
        _title = string.IsNullOrWhiteSpace(store.State.Title) ? DefaultTitle : store.State.Title;
        _isPinned = store.State.IsPinned;
        _selectedFont = fontCatalog.Find(store.State.Font);

        foreach (var item in store.State.Items)
            Items.Add(Track(new TodoItemViewModel(item.Text, item.IsDone, item.Color)));

        palette.Changed += () =>
        {
            foreach (var item in Items)
                ApplyColor(item);
            UpdateFilters();
        };
        VisibleItems = new ListCollectionView(Items);
        UpdateFilters();

        AddCommand = new RelayCommand<string>(Add);
        DeleteCommand = new RelayCommand<TodoItemViewModel>(Delete);
    }

    public ObservableCollection<TodoItemViewModel> Items { get; } = [];

    /// <summary>화면에 보이는 할 일. 색깔별로 모아 보는 중이면 <see cref="Items"/>에서 그 색만 걸러 낸다.</summary>
    public ListCollectionView VisibleItems { get; }

    /// <summary>보이는 할 일 중 완료한 것의 수. 0이면 한꺼번에 지우는 버튼이 보이지 않는다.</summary>
    public int DoneCount => Items.Count(i => i.IsDone && IsVisible(i));

    public SettingsViewModel Settings { get; }

    public ColorPalette Palette { get; }

    /// <summary>색을 만들거나 고치는 창의 값.</summary>
    public ColorMakerViewModel ColorMaker { get; }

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
                _store.Update(s => s.Title = title == DefaultTitle ? null : title);
        }
    }

    public bool IsPinned
    {
        get => _isPinned;
        set
        {
            if (Set(ref _isPinned, value))
                _store.Update(s => s.IsPinned = value);
        }
    }

    /// <summary>글꼴 목록. <see cref="LoadFonts"/>를 부르기 전에는 비어 있다.</summary>
    public IReadOnlyList<FontOption> Fonts
    {
        get => _fonts;
        private set => Set(ref _fonts, value);
    }

    public FontOption SelectedFont
    {
        get => _selectedFont;
        set
        {
            // 목록이 비어 있거나 바뀌는 동안 ListBox가 null을 보낼 수 있다.
            if (value is not null && Set(ref _selectedFont, value))
                _store.Update(s => s.Font = value.Key);
        }
    }

    public void LoadFonts()
    {
        if (_fonts.Count > 0)
            return;
        Fonts = _fontCatalog.GetAll();
        OnPropertyChanged(nameof(SelectedFont)); // 이제 목록이 생겼으니 선택 표시를 맞춘다.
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
        OnItemsChanged();
    }

    private void Delete(TodoItemViewModel item) => Delete(i => i == item);

    /// <summary>보이는 할 일 중 완료한 것을 모두 지운다. 되돌리면 한꺼번에 돌아온다.</summary>
    public void DeleteDone() => Delete(i => i.IsDone && IsVisible(i));

    private void Delete(Func<TodoItemViewModel, bool> match)
    {
        List<(int Index, TodoItemViewModel Item)> deleted = [.. Items.Index().Where(row => match(row.Item))];
        if (deleted.Count == 0)
            return;
        // 앞에서부터 지우면 뒤의 번호가 당겨지므로 뒤에서부터 지운다.
        foreach (var (index, item) in Enumerable.Reverse(deleted))
        {
            item.PropertyChanged -= OnItemChanged;
            Items.RemoveAt(index);
        }
        AddUndoStep(new Deletion(deleted));
        OnItemsChanged();
    }

    /// <summary>색을 목록에서 지운다. 그 색을 쓰던 할 일은 색만 없어지고 남는다. 되돌리면 색과 칠한 것이 함께 돌아온다.</summary>
    public void DeleteColor(TodoColor color)
    {
        List<TodoItemViewModel> painted = [.. Items.Where(i => i.ColorKey == color.Key)];
        Repaint(painted, null);
        AddUndoStep(new ColorDeletion(color, Palette.Remove(color), painted));
    }

    /// <summary>
    /// "삭제 취소" 버튼으로 되돌릴 수 있는 횟수. 0이면 버튼이 보이지 않는다.
    /// 방금 지운 것만 센다. 오래전에 지운 것까지 버튼으로 되살아나면 놀랄 수 있기 때문이다. Ctrl+Z는 끝까지 되돌린다.
    /// </summary>
    public int UndoOffers
    {
        get => _undoOffers;
        private set => Set(ref _undoOffers, value);
    }

    public void WithdrawUndoOffers() => UndoOffers = 0;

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
        // 그사이 지웠거나 다른 색을 칠한 할 일은 그대로 둔다.
        List<TodoItemViewModel> painted = [.. deletion.Painted.Where(i => i.ColorKey is null && Items.Contains(i))];
        if (painted.Count == 0)
            return null;
        if (!painted.All(IsVisible))
            ShowOnly(null);
        Repaint(painted, deletion.Color.Key);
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
        // Color처럼 저장된 값에서 계산되는 것이 바뀔 때는 저장하지 않는다.
        if (e.PropertyName is nameof(TodoItemViewModel.Text) or nameof(TodoItemViewModel.IsDone) or nameof(TodoItemViewModel.ColorKey))
            OnItemsChanged();
    }

    private void OnItemsChanged()
    {
        UpdateFilters();
        OnPropertyChanged(nameof(DoneCount));
        _store.Update(s =>
            s.Items = [.. Items.Select(i => new TodoItem { Text = i.Text, IsDone = i.IsDone, Color = i.ColorKey })]);
    }

    /// <summary>Ctrl+Z 한 번으로 되돌릴 것. 앱을 끄면 사라진다.</summary>
    private abstract class UndoStep;

    /// <summary>지운 색과 있던 자리, 그 색을 쓰던 할 일들.</summary>
    private sealed class ColorDeletion(TodoColor color, int index, List<TodoItemViewModel> painted) : UndoStep
    {
        public TodoColor Color { get; } = color;
        public int Index { get; } = index;
        public List<TodoItemViewModel> Painted { get; } = painted;
    }

    /// <summary>한 번에 지운 할 일들과 지우기 전의 자리.</summary>
    private sealed class Deletion(List<(int Index, TodoItemViewModel Item)> rows) : UndoStep
    {
        public List<(int Index, TodoItemViewModel Item)> Rows { get; } = rows;

        /// <summary>지운 뒤에 새로 추가한 할 일의 수.</summary>
        public int Shift { get; set; }
    }
}

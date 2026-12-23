using System.Collections.ObjectModel;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>모든 할 일 목록. 목록 하나가 창 하나이고, 하나는 늘 남아 있다.</summary>
public sealed class TodoLists : ObservableObject
{
    private readonly StateStore _store;
    private readonly SettingsViewModel _settings;
    private readonly ColorList _colors;
    private readonly ObservableCollection<MainViewModel> _items;

    public TodoLists(StateStore store, SettingsViewModel settings, ColorList colors)
    {
        _store = store;
        _settings = settings;
        _colors = colors;
        _items = [.. store.State.Lists.Select(Create)];
    }

    public IReadOnlyList<MainViewModel> Items => _items;

    /// <summary>마지막 하나는 지울 수 없다.</summary>
    public bool CanRemove => _items.Count > 1;

    /// <summary>모두 숨어 있을 때 열 목록. 가장 나중에 숨긴 것이다.</summary>
    public MainViewModel LastHidden => _items.MaxBy(l => l.State.HiddenAt ?? DateTime.MinValue)!;

    /// <summary>모든 목록에서 반복하는 날이 다시 온 할 일의 체크를 푼다.</summary>
    public void Renew(DateOnly today)
    {
        foreach (var list in _items)
            list.Renew(today);
    }

    /// <summary>빈 목록을 만든다. 테마와 창의 크기는 <paramref name="like"/>에서 가져오고, 그 뒤로는 따로 바뀐다.</summary>
    public MainViewModel Add(MainViewModel like)
    {
        var state = new ListState
        {
            Title = NewTitle(),
            IsNew = true,
            Theme = like.State.Theme,
            NoteColor = like.State.NoteColor,
            WindowWidth = like.State.WindowWidth,
            WindowHeight = like.State.WindowHeight,
        };
        _store.Update(s => s.Lists.Add(state));
        var list = Create(state);
        _items.Add(list);
        OnPropertyChanged(nameof(CanRemove));
        return list;
    }

    /// <summary>목록을 할 일과 함께 지운다. 되돌릴 수 없으므로 묻는 것은 부르는 쪽에서 먼저 한다.</summary>
    /// <returns>마지막 하나라서 지우지 않았으면 false.</returns>
    public bool Remove(MainViewModel list)
    {
        if (!CanRemove || !_items.Remove(list))
            return false;
        list.Detach();
        _store.Update(s => s.Lists.Remove(list.State));
        OnPropertyChanged(nameof(CanRemove));
        return true;
    }

    private MainViewModel Create(ListState state) => new(_store, state, this, _settings, _colors);

    /// <summary>트레이 메뉴에서 구별되도록 "할 일 2", "할 일 3"처럼 아직 없는 이름을 붙인다. 기본 제목이면 null이다.</summary>
    private string? NewTitle()
    {
        var used = _items.Select(l => l.Title).ToHashSet();
        if (!used.Contains(MainViewModel.DefaultTitle))
            return null;
        var number = 2;
        while (used.Contains($"{MainViewModel.DefaultTitle} {number}"))
            number++;
        return $"{MainViewModel.DefaultTitle} {number}";
    }
}

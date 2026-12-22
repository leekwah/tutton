using System.Collections.ObjectModel;
using System.ComponentModel;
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
    private string _title;
    private bool _isPinned;
    private FontOption _selectedFont;
    private IReadOnlyList<FontOption> _fonts = [];

    public MainViewModel(StateStore store, FontCatalog fontCatalog, SettingsViewModel settings)
    {
        _store = store;
        _fontCatalog = fontCatalog;
        Settings = settings;
        _title = string.IsNullOrWhiteSpace(store.State.Title) ? DefaultTitle : store.State.Title;
        _isPinned = store.State.IsPinned;
        _selectedFont = fontCatalog.Find(store.State.Font);

        foreach (var item in store.State.Items)
            Items.Add(Track(new TodoItemViewModel(item.Text, item.IsDone)));

        AddCommand = new RelayCommand<string>(Add);
        DeleteCommand = new RelayCommand<TodoItemViewModel>(Delete);
    }

    public ObservableCollection<TodoItemViewModel> Items { get; } = [];

    public SettingsViewModel Settings { get; }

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

    private void Add(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return;
        Items.Insert(0, Track(new TodoItemViewModel(text)));
        SaveItems();
    }

    private void Delete(TodoItemViewModel item)
    {
        if (!Items.Remove(item))
            return;
        item.PropertyChanged -= OnItemChanged;
        SaveItems();
    }

    private TodoItemViewModel Track(TodoItemViewModel item)
    {
        item.PropertyChanged += OnItemChanged;
        return item;
    }

    private void OnItemChanged(object? sender, PropertyChangedEventArgs e) => SaveItems();

    private void SaveItems() => _store.Update(s =>
        s.Items = [.. Items.Select(i => new TodoItem { Text = i.Text, IsDone = i.IsDone })]);
}

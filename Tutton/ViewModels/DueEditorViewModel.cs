using System.Windows.Input;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>달력에서 고르고 있는 것. 마감일은 늘 달력이 보이고, 반복은 시작일이나 종료일 칸을 눌렀을 때만 보인다.</summary>
public enum DueField { None, Date, Start, End }

/// <summary>마감일과 반복을 정하는 창의 값. 저장을 누르기 전에는 할 일을 바꾸지 않는다.</summary>
public sealed class DueEditorViewModel : ObservableObject
{
    private DateOnly _today;
    private bool _repeats;
    private DateOnly? _date;
    private DateOnly _start;
    private DateOnly? _end;
    private string _timeText = "";
    private TimeOnly? _time;
    private DueField _field;
    private DateOnly _month;
    private IReadOnlyList<CalendarDay> _calendar = [];

    public DueEditorViewModel()
    {
        Days = [.. DueDates.Week.Select(d => new RepeatDay(d, Refresh))];
        MoveMonthCommand = new RelayCommand<string>(step => ShowMonth(_month.AddMonths(int.Parse(step))));
        PickCommand = new RelayCommand<CalendarDay>(day => Pick(day.Date));
        SetDaysCommand = new RelayCommand<string>(SetDays);
    }

    /// <summary>창 위쪽에 보이는 할 일의 내용.</summary>
    public string Title { get; private set; } = "";

    /// <summary>이미 정한 것이 있어서 없앨 수 있는지.</summary>
    public bool CanClear { get; private set; }

    /// <summary>없애는 버튼의 글자. 지금 보고 있는 쪽이 아니라 할 일에 이미 정해 둔 쪽을 말한다.</summary>
    public string ClearText { get; private set; } = "";

    /// <summary>고를 수 있는 시간. 다른 시간은 칸에 직접 적는다.</summary>
    public IReadOnlyList<string> Times { get; } =
        [.. Enumerable.Range(0, 48).Select(i => DueDates.Text(TimeOnly.MinValue.AddMinutes(30 * i)))];

    public ICommand MoveMonthCommand { get; }
    public ICommand PickCommand { get; }
    public ICommand SetDaysCommand { get; }

    public void Start(TodoItemViewModel item, DateOnly today)
    {
        var due = item.Due;
        Title = item.Text;
        CanClear = due is not null;
        ClearText = due is { IsRepeating: true } ? "반복 없애기" : "마감일 없애기";
        _today = today;
        _repeats = due is { IsRepeating: true };
        _date = _repeats ? null : due?.Date;
        _start = due?.Start ?? today;
        _end = due?.End;
        _time = due?.Time;
        _timeText = _time is { } time ? DueDates.Text(time) : "";
        foreach (var day in Days)
            day.Show(due?.Days.Contains(day.Day) == true);
        _field = _repeats ? DueField.None : DueField.Date;
        _month = _date ?? today;
        OnPropertyChanged(""); // 빈 이름은 모든 값이 바뀌었다는 뜻이다.
        ShowMonth(_month);
    }

    /// <summary>지금 고른 것. 날짜나 요일을 고르지 않았으면 null이고 저장할 수 없다.</summary>
    public Due? Result
    {
        get
        {
            if (!IsTimeReadable)
                return null;
            if (!_repeats)
                return _date is null ? null : new Due { Date = _date, Time = _time };
            DayOfWeek[] days = [.. Days.Where(d => d.IsOn).Select(d => d.Day)];
            return days.Length == 0 || !DueDates.HasAnyDay(days, _start, _end)
                ? null
                : new Due { Days = days, Start = _start, End = _end, Time = _time };
        }
    }

    public bool CanSave => Result is not null;

    public string Summary => Result is { } due ? DueDates.Summarize(due, _today)
        : !IsTimeReadable ? "시간은 오후 3:30처럼 적어 주세요."
        : !_repeats ? "날짜를 골라 주세요."
        : Days.Any(d => d.IsOn) ? "시작일과 종료일 사이에 고른 요일이 없어요."
        : "반복할 요일을 골라 주세요.";

    // ───────── 마감일과 반복 ─────────

    public bool Repeats
    {
        get => _repeats;
        set
        {
            if (!Set(ref _repeats, value))
                return;
            OnPropertyChanged(nameof(IsOnce));
            Open(value ? DueField.None : DueField.Date);
            Refresh();
        }
    }

    public bool IsOnce
    {
        get => !_repeats;
        set => Repeats = !value;
    }

    public IReadOnlyList<RepeatDay> Days { get; }

    /// <param name="days">켤 요일의 번호를 이어 쓴 것. 0이 일요일이다.</param>
    private void SetDays(string days)
    {
        foreach (var day in Days)
            day.Show(days.Contains((char)('0' + (int)day.Day)));
        Refresh();
    }

    public string StartText => DueDates.Long(_start, _today);
    public string EndText => _end is { } end ? DueDates.Long(end, _today) : "종료일 없음";
    public bool HasEnd => _end is not null;

    public void ClearEnd()
    {
        _end = null;
        if (_field == DueField.End)
            Open(DueField.None);
        Refresh();
    }

    // ───────── 시간 ─────────

    /// <summary>시간 칸의 글자. 적는 동안에는 적은 그대로 두고, <see cref="TidyTime"/>에서 "오후 3:30" 꼴로 고친다.</summary>
    public string TimeText
    {
        get => _timeText;
        set
        {
            if (!Set(ref _timeText, value))
                return;
            _time = DueDates.ParseTime(value);
            OnPropertyChanged(nameof(HasTime));
            Refresh();
        }
    }

    public bool HasTime => _timeText.Length > 0;

    /// <summary>적은 글자를 시간으로 읽을 수 있는지. 비어 있으면 시간을 정하지 않은 것이다.</summary>
    private bool IsTimeReadable => _time is not null || string.IsNullOrWhiteSpace(_timeText);

    /// <summary>칸을 벗어날 때 부른다. 읽을 수 없는 글자는 고칠 수 있게 남겨 둔다.</summary>
    public void TidyTime()
    {
        if (IsTimeReadable)
            TimeText = _time is { } time ? DueDates.Text(time) : "";
    }

    /// <summary>방향키로 30분씩 옮긴다. 정한 시간이 없으면 오전 9시에서 시작한다.</summary>
    public void MoveTime(int steps) => TimeText = DueDates.Text(_time?.AddMinutes(30 * steps) ?? new TimeOnly(9, 0));

    /// <summary>시간 목록에서 먼저 보여 줄 줄. 정한 시간이 없으면 오전 9시다.</summary>
    public int NearestTime => _time is { } time ? time.Hour * 2 + time.Minute / 30 : 18;

    // ───────── 달력 ─────────

    public bool ShowsCalendar => _field != DueField.None;

    public bool PicksStart
    {
        get => _field == DueField.Start;
        set => Open(value ? DueField.Start : DueField.None);
    }

    public bool PicksEnd
    {
        get => _field == DueField.End;
        set => Open(value ? DueField.End : DueField.None);
    }

    public string MonthText => $"{_month.Year}년 {_month.Month}월";

    /// <summary>1일 앞에 비워 둘 칸의 수.</summary>
    public int FirstColumn => Array.IndexOf(DueDates.Week, _month.DayOfWeek);

    public IReadOnlyList<CalendarDay> Calendar => _calendar;

    private DateOnly? Picked => _field switch
    {
        DueField.Date => _date,
        DueField.Start => _start,
        DueField.End => _end,
        _ => null,
    };

    private void Open(DueField field)
    {
        if (_field == field)
            return;
        _field = field;
        OnPropertyChanged(nameof(ShowsCalendar));
        OnPropertyChanged(nameof(PicksStart));
        OnPropertyChanged(nameof(PicksEnd));
        if (field != DueField.None)
            ShowMonth(Picked ?? (field == DueField.End ? _start : _today));
    }

    private void ShowMonth(DateOnly month)
    {
        _month = new DateOnly(month.Year, month.Month, 1);
        _calendar = [.. Enumerable.Range(0, DateTime.DaysInMonth(month.Year, month.Month)).Select(i => _month.AddDays(i))
            .Select(d => new CalendarDay(d, d == _today, _field != DueField.End || d >= _start) { IsPicked = d == Picked })];
        OnPropertyChanged(nameof(MonthText));
        OnPropertyChanged(nameof(FirstColumn));
        OnPropertyChanged(nameof(Calendar));
    }

    private void Pick(DateOnly date)
    {
        switch (_field)
        {
            case DueField.Date:
                _date = date;
                // 칸을 새로 만들면 누른 버튼이 사라져 키보드 포커스를 잃으므로 표시만 옮긴다.
                foreach (var day in _calendar)
                    day.IsPicked = day.Date == date;
                break;
            case DueField.Start:
                _start = date;
                if (_end < _start)
                    _end = null;
                Open(DueField.None);
                break;
            case DueField.End:
                _end = date;
                Open(DueField.None);
                break;
        }
        Refresh();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(StartText));
        OnPropertyChanged(nameof(EndText));
        OnPropertyChanged(nameof(HasEnd));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(CanSave));
    }
}

/// <summary>반복할 요일 하나.</summary>
public sealed class RepeatDay(DayOfWeek day, Action changed) : ObservableObject
{
    private bool _isOn;

    public DayOfWeek Day { get; } = day;
    public string Name { get; } = DueDates.NameOf(day).ToString();
    public string FullName => $"{Name}요일";

    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (Set(ref _isOn, value))
                changed();
        }
    }

    /// <summary>여러 요일을 한꺼번에 바꿀 때 쓴다. 알리는 것은 부르는 쪽에서 한 번만 한다.</summary>
    public void Show(bool isOn) => Set(ref _isOn, isOn, nameof(IsOn));
}

/// <summary>달력의 하루.</summary>
public sealed class CalendarDay(DateOnly date, bool isToday, bool isEnabled) : ObservableObject
{
    private bool _isPicked;

    public DateOnly Date { get; } = date;
    public int Day => Date.Day;
    public string Name => $"{Date.Month}월 {Date.Day}일 {DueDates.NameOf(Date.DayOfWeek)}요일";
    public bool IsToday { get; } = isToday;
    public bool IsEnabled { get; } = isEnabled;

    public bool IsPicked
    {
        get => _isPicked;
        set => Set(ref _isPicked, value);
    }
}

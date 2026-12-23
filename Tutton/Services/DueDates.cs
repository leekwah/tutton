using System.Text.RegularExpressions;
using Tutton.Models;

namespace Tutton.Services;

/// <summary>마감일과 반복의 날짜 계산과 문장. 지금 시각을 밖에서 받으므로 아무 날짜로나 시험할 수 있다.</summary>
public static partial class DueDates
{
    /// <summary>한 주를 월요일부터 늘어놓은 순서.</summary>
    public static readonly DayOfWeek[] Week =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private const string DayNames = "일월화수목금토"; // DayOfWeek의 번호는 일요일이 0이다.

    public static char NameOf(DayOfWeek day) => DayNames[(int)day];

    /// <summary>할 일을 완료한 날의 다음 날부터 오늘까지 반복하는 날이 있었는지. 있었으면 체크를 풀 때다.</summary>
    public static bool ComesBack(Due due, DateOnly doneOn, DateOnly today)
    {
        if (!due.IsRepeating)
            return false;
        // 일주일이면 모든 요일이 한 번씩 나오므로, 오래 꺼져 있었어도 마지막 7일만 보면 된다.
        var last = due.End < today ? due.End.Value : today;
        for (var day = last; day > doneOn && day >= due.Start && day > last.AddDays(-7); day = day.AddDays(-1))
        {
            if (due.Days.Contains(day.DayOfWeek))
                return true;
        }
        return false;
    }

    /// <summary>시작일과 종료일 사이에 반복하는 날이 하나라도 있는지.</summary>
    public static bool HasAnyDay(IReadOnlyCollection<DayOfWeek> days, DateOnly start, DateOnly? end) =>
        Enumerable.Range(0, 7).Select(start.AddDays).Any(d => (end is null || d <= end) && days.Contains(d.DayOfWeek));

    // ───────── 문장 ─────────

    /// <summary>줄에 마우스를 올리면 나오는 자세한 일정.</summary>
    public static string Describe(Due due, bool isDone, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var time = due.Time is { } at ? " " + Text(at) : "";
        if (due.IsRepeating)
        {
            var text = Text(due.Days) + time;
            if (due.End < today)
                return text + ", 끝남";
            if (due.Start > today)
                text += $", {Short(due.Start.Value, today)}부터";
            return due.End is { } end ? $"{text}, {Short(end, today)}까지" : text;
        }

        var date = due.Date!.Value;
        var day = $"{Short(date, today)} {NameOf(date.DayOfWeek)}요일{time}";
        var late = today.DayNumber - date.DayNumber;
        if (!isDone && late > 0)
            return $"{day}, {late}일 지남";
        if (!isDone && late == 0 && due.Time < TimeOnly.FromDateTime(now))
            return $"{day}, 지남";
        return late switch { 0 => "오늘, ", -1 => "내일, ", _ => "" } + day + "까지";
    }

    /// <summary>정하는 창의 아래쪽에 나오는, 지금 고른 것을 풀어 쓴 문장. 반복은 길어서 두 줄로 나눈다.</summary>
    public static string Summarize(Due due, DateOnly today)
    {
        var time = due.Time is { } at ? " " + Text(at) : "";
        if (!due.IsRepeating)
            return $"{Long(due.Date!.Value, today)}{time}까지";
        var start = due.Start == today ? "오늘" : Long(due.Start!.Value, today);
        return $"{Text(due.Days)}{time} 반복\n{start}부터 " + (due.End is { } end ? $"{Long(end, today)}까지" : "계속");
    }

    /// <summary>"12월 24일 목요일". 올해가 아니면 연도를 붙인다.</summary>
    public static string Long(DateOnly date, DateOnly today) =>
        (date.Year == today.Year ? "" : $"{date.Year}년 ") + $"{date.Month}월 {date.Day}일 {NameOf(date.DayOfWeek)}요일";

    private static string Short(DateOnly date, DateOnly today) =>
        (date.Year == today.Year ? "" : $"{date.Year}.") + $"{date.Month}.{date.Day}";

    /// <summary>"오후 3:00"</summary>
    public static string Text(TimeOnly time) =>
        $"{(time.Hour < 12 ? "오전" : "오후")} {(time.Hour % 12 == 0 ? 12 : time.Hour % 12)}:{time.Minute:00}";

    private static string Text(IReadOnlyCollection<DayOfWeek> days)
    {
        var weekend = days.Count(d => d is DayOfWeek.Saturday or DayOfWeek.Sunday);
        return (days.Count, weekend) switch
        {
            (7, _) => "매일",
            (5, 0) => "평일",
            (2, 2) => "주말",
            _ => "매주 " + string.Join('·', Week.Where(days.Contains).Select(NameOf)),
        };
    }

    // ───────── 시간 읽기 ─────────

    /// <summary>"오후 3시 반", "15:30", "9" 같은 글자를 시간으로 읽는다. 읽을 수 없으면 null.</summary>
    public static TimeOnly? ParseTime(string text)
    {
        if (TimePattern().Match(text.Trim()) is not { Success: true } match)
            return null;
        var hour = int.Parse(match.Groups["hour"].ValueSpan);
        var minute = match.Groups["minute"].Value switch { "" => 0, "반" => 30, var number => int.Parse(number) };
        var half = match.Groups["half"].Value;
        if (half.Length > 0)
        {
            if (hour is < 1 or > 12)
                return null;
            hour = hour % 12 + (half == "오후" ? 12 : 0);
        }
        return hour < 24 && minute < 60 ? new TimeOnly(hour, minute) : null;
    }

    // \d는 다른 나라의 숫자까지 받아서 int.Parse가 실패할 수 있다.
    [GeneratedRegex(@"^(?<half>오전|오후)?\s*(?<hour>[0-9]{1,2})\s*[시:]?\s*(?<minute>[0-9]{1,2}|반)?\s*분?$")]
    private static partial Regex TimePattern();
}

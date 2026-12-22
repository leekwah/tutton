using System.Windows.Media;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>
/// 할 일에 칠할 수 있는 색 목록. 처음에는 기본 색으로 시작하고, 기본 색과 직접 추가한 색을 똑같이 고치고 지운다.
/// 할 일에는 색의 <see cref="TodoColor.Key"/>만 저장되므로, 색을 고치면 그 색을 쓰는 할 일이 모두 따라 바뀐다.
/// </summary>
public sealed class ColorPalette : ObservableObject
{
    private readonly StateStore _store;
    private readonly IReadOnlyList<TodoColor> _defaults;
    private readonly Color _surface;
    private readonly List<TodoColor> _colors;

    /// <param name="defaults">기본 색. 값은 Themes/Theme.xaml의 DefaultColors에 있다.</param>
    /// <param name="surface">할 일의 바탕색. 만든 색의 글자가 이 위에서 읽히는지 본다.</param>
    public ColorPalette(StateStore store, IReadOnlyList<TodoColor> defaults, Color surface)
    {
        _store = store;
        _defaults = defaults;
        _surface = surface;
        _colors = [.. (store.State.Colors is { } saved ? saved.Select(Load) : LoadOld(store.State)).OfType<TodoColor>().DistinctBy(c => c.Key)];
    }

    /// <summary>색이 추가되거나 바뀌거나 없어졌을 때. 할 일에 입힌 색을 다시 찾아야 한다.</summary>
    public event Action? Changed;

    public IReadOnlyList<TodoColor> Colors => _colors;

    public TodoColor? Find(string? key) => _colors.Find(c => c.Key == key);

    /// <summary>아직 목록에 넣지 않은 색. 만드는 동안 미리 보는 데 쓴다.</summary>
    public TodoColor Preview(Color color) => Make("", color);

    /// <summary>색을 추가한다. 같은 색이 이미 있으면 그것을 돌려준다.</summary>
    public TodoColor Add(Color color)
    {
        if (_colors.Find(c => c.Value == color) is { } same)
            return same;
        // 색을 고쳐도 Key는 그대로라서, 다른 색이 이미 이 값을 이름으로 쓰고 있을 수 있다.
        var hex = ColorMath.ToHex(color);
        var key = hex;
        for (var n = 2; Find(key) is not null; n++)
            key = $"{hex}-{n}";
        var added = Make(key, color);
        Insert(_colors.Count, added);
        return added;
    }

    public void Insert(int index, TodoColor color)
    {
        _colors.Insert(Math.Min(index, _colors.Count), color);
        SaveAndNotify();
    }

    public void Change(TodoColor color, Color value)
    {
        var index = _colors.IndexOf(color);
        if (index < 0 || color.Value == value)
            return;
        _colors[index] = Make(color.Key, value);
        SaveAndNotify();
    }

    /// <summary>색을 빼고 있던 자리를 돌려준다. 그 색을 쓰던 할 일은 MainViewModel이 정리한다.</summary>
    public int Remove(TodoColor color)
    {
        var index = _colors.IndexOf(color);
        if (index >= 0)
        {
            _colors.RemoveAt(index);
            SaveAndNotify();
        }
        return index;
    }

    /// <summary>기본 색 중에 고치거나 지운 것이 있는지.</summary>
    public bool CanRestoreDefaults => _defaults.Any(d => Find(d.Key)?.Value != d.Value);

    /// <summary>기본 색을 처음 값으로 맨 앞에 되돌린다. 직접 추가한 색은 그 뒤에 그대로 남는다.</summary>
    public void RestoreDefaults()
    {
        _colors.RemoveAll(c => _defaults.Any(d => d.Key == c.Key));
        _colors.InsertRange(0, _defaults);
        SaveAndNotify();
    }

    private void SaveAndNotify()
    {
        _store.Update(s =>
        {
            s.Colors = [.. _colors.Select(c => new SavedColor { Key = c.Key, Value = ColorMath.ToHex(c.Value) })];
            s.MyColors = null;
        });
        OnPropertyChanged(nameof(CanRestoreDefaults));
        Changed?.Invoke();
    }

    private TodoColor? Load(SavedColor? saved) =>
        !string.IsNullOrWhiteSpace(saved?.Key) && ColorMath.TryParse(saved.Value, out var value) ? Make(saved.Key, value) : null;

    /// <summary>색 목록을 저장하지 않던 때의 파일. 기본 색에, 그때 "내 색"으로 추가했거나 할 일에 칠해 둔 색 값을 더한다.</summary>
    private IEnumerable<TodoColor?> LoadOld(AppState state) =>
        _defaults.Concat((state.MyColors ?? []).Concat(state.Items.Select(i => i.Color)).Select(hex => Load(new SavedColor { Key = hex!, Value = hex! })));

    /// <summary>기본 색과 같은 값이면 이름과 글자색도 기본 색의 것을 쓴다. 아니면 글자를 읽힐 만큼 진하게 한다.</summary>
    private TodoColor Make(string key, Color value)
    {
        if (_defaults.FirstOrDefault(d => d.Value == value) is { } known)
            return known.Key == key ? known : new TodoColor { Key = key, Name = known.Name, Line = known.Line, Text = known.Text };
        return new TodoColor
        {
            Key = key,
            Name = ColorMath.ToHex(value),
            Line = Frozen(value),
            Text = Frozen(ColorMath.Readable(value, _surface)),
        };

        static SolidColorBrush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
    }
}

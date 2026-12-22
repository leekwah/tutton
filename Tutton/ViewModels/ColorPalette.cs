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
    private readonly List<TodoColor> _colors;
    private Color _surface;

    /// <param name="defaults">기본 색. 값은 Themes/Theme.xaml의 DefaultColors에 있다.</param>
    /// <param name="surface">할 일의 바탕색. 만든 색의 글자가 이 위에서 읽히는지 본다.</param>
    public ColorPalette(StateStore store, IReadOnlyList<TodoColor> defaults, Color surface)
    {
        _store = store;
        _defaults = defaults;
        _surface = surface;
        _colors = [.. (store.State.Colors is { } saved ? saved.Select(Load) : LoadOld(store.State)).OfType<TodoColor>().DistinctBy(c => c.Key)];
    }

    /// <summary>테마가 바뀌어 할 일의 바탕색이 달라졌을 때. 고른 색은 그대로 두고 글자색만 새 바탕에 맞춘다. 저장할 것은 없다.</summary>
    public void UseSurface(Color surface)
    {
        if (surface == _surface)
            return;
        _surface = surface;
        for (var i = 0; i < _colors.Count; i++)
            _colors[i] = Make(_colors[i].Key, _colors[i].Value);
        Changed?.Invoke();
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
        Insert(_colors.Count, Make(key, color));
        return _colors[^1];
    }

    public void Insert(int index, TodoColor color)
    {
        // 되살리는 색은 지울 때의 테마에 맞춘 것일 수 있어서 글자색을 다시 정한다.
        _colors.Insert(Math.Min(index, _colors.Count), Make(color.Key, color.Value));
        SaveAndNotify();
    }

    public void Change(TodoColor color, Color value)
    {
        var index = IndexOf(color);
        if (index < 0 || color.Value == value)
            return;
        _colors[index] = Make(color.Key, value);
        SaveAndNotify();
    }

    /// <summary>색을 빼고 있던 자리를 돌려준다. 그 색을 쓰던 할 일은 MainViewModel이 정리한다.</summary>
    public int Remove(TodoColor color)
    {
        var index = IndexOf(color);
        if (index >= 0)
        {
            _colors.RemoveAt(index);
            SaveAndNotify();
        }
        return index;
    }

    /// <summary>색이 목록의 몇 번째인지. 테마가 바뀌면 목록이 새로 만들어지므로 Key로 찾는다.</summary>
    public int IndexOf(TodoColor color) => _colors.FindIndex(c => c.Key == color.Key);

    /// <summary>기본 색 중에 고치거나 지운 것이 있는지.</summary>
    public bool CanRestoreDefaults => _defaults.Any(d => Find(d.Key)?.Value != d.Value);

    /// <summary>기본 색을 처음 값으로 맨 앞에 되돌린다. 직접 추가한 색은 그 뒤에 그대로 남는다.</summary>
    public void RestoreDefaults()
    {
        _colors.RemoveAll(c => _defaults.Any(d => d.Key == c.Key));
        _colors.InsertRange(0, _defaults.Select(d => Make(d.Key, d.Value)));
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
        _defaults.Select(d => Make(d.Key, d.Value)).Concat((state.MyColors ?? []).Concat(state.Items.Select(i => i.Color)).Select(hex => Load(new SavedColor { Key = hex!, Value = hex! })));

    /// <summary>기본 색과 같은 값이면 이름과 글자색도 기본 색의 것을 쓴다. 그 글자색이 지금 바탕에서 읽히지 않거나 다른 색이면 읽히는 색을 찾는다.</summary>
    private TodoColor Make(string key, Color value)
    {
        var known = _defaults.FirstOrDefault(d => d.Value == value);
        return new TodoColor
        {
            Key = key,
            Name = known?.Name ?? ColorMath.ToHex(value),
            Line = Frozen(value),
            Text = known is not null && ColorMath.IsReadable(known.Text.Color, _surface) ? known.Text : Frozen(ColorMath.Readable(value, _surface)),
        };

        static SolidColorBrush Frozen(Color c)
        {
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }
    }
}

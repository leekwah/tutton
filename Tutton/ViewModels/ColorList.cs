using System.Windows.Media;
using Tutton.Models;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>
/// 할 일에 칠할 수 있는 색들. 모든 창이 함께 쓴다. 처음에는 기본 색으로 시작하고, 기본 색과 직접 추가한 색을 똑같이 고치고 지운다.
/// 글자색은 창의 테마에 따라 달라지므로 여기에는 없고, 창마다 있는 <see cref="ColorPalette"/>가 정한다.
/// </summary>
public sealed class ColorList
{
    private readonly StateStore _store;
    private readonly List<(string Key, Color Value)> _colors;

    /// <param name="defaults">기본 색. 값은 Themes/Theme.xaml의 DefaultColors에 있다.</param>
    public ColorList(StateStore store, IReadOnlyList<TodoColor> defaults)
    {
        _store = store;
        Defaults = defaults;
        _colors = [.. (store.State.Colors is { } saved ? saved.SelectMany(c => Load(c?.Key, c?.Value)) : LoadOld(store.State)).DistinctBy(c => c.Key)];
    }

    /// <summary>색이 추가되거나 바뀌거나 없어졌을 때.</summary>
    public event Action? Changed;

    public IReadOnlyList<TodoColor> Defaults { get; }

    public IReadOnlyList<(string Key, Color Value)> Colors => _colors;

    /// <summary>색을 추가하고 그 이름을 돌려준다. 같은 색이 이미 있으면 그것의 이름을 돌려준다.</summary>
    public string Add(Color color)
    {
        if (_colors.FindIndex(c => c.Value == color) is >= 0 and var same)
            return _colors[same].Key;
        // 색을 고쳐도 Key는 그대로라서, 다른 색이 이미 이 값을 이름으로 쓰고 있을 수 있다.
        var hex = ColorMath.ToHex(color);
        var key = hex;
        for (var n = 2; IndexOf(key) >= 0; n++)
            key = $"{hex}-{n}";
        Insert(_colors.Count, key, color);
        return key;
    }

    public void Insert(int index, string key, Color value)
    {
        _colors.Insert(Math.Min(index, _colors.Count), (key, value));
        SaveAndNotify();
    }

    public void Change(string key, Color value)
    {
        var index = IndexOf(key);
        if (index < 0 || _colors[index].Value == value)
            return;
        _colors[index] = (key, value);
        SaveAndNotify();
    }

    /// <summary>색을 빼고 있던 자리를 돌려준다. 그 색을 쓰던 할 일은 MainViewModel이 정리한다.</summary>
    public int Remove(string key)
    {
        var index = IndexOf(key);
        if (index >= 0)
        {
            _colors.RemoveAt(index);
            SaveAndNotify();
        }
        return index;
    }

    public int IndexOf(string key) => _colors.FindIndex(c => c.Key == key);

    /// <summary>기본 색 중에 고치거나 지운 것이 있는지.</summary>
    public bool CanRestoreDefaults => Defaults.Any(d => !_colors.Contains((d.Key, d.Value)));

    /// <summary>기본 색을 처음 값으로 맨 앞에 되돌린다. 직접 추가한 색은 그 뒤에 그대로 남는다.</summary>
    public void RestoreDefaults()
    {
        _colors.RemoveAll(c => Defaults.Any(d => d.Key == c.Key));
        _colors.InsertRange(0, Defaults.Select(d => (d.Key, d.Value)));
        SaveAndNotify();
    }

    private void SaveAndNotify()
    {
        _store.Update(s =>
        {
            s.Colors = [.. _colors.Select(c => new SavedColor { Key = c.Key, Value = ColorMath.ToHex(c.Value) })];
            s.MyColors = null;
        });
        Changed?.Invoke();
    }

    /// <summary>읽을 수 없는 색이면 비어 있다.</summary>
    private static IEnumerable<(string Key, Color Value)> Load(string? key, string? hex) =>
        !string.IsNullOrWhiteSpace(key) && ColorMath.TryParse(hex, out var value) ? [(key, value)] : [];

    /// <summary>색 목록을 저장하지 않던 때의 파일. 기본 색에, 그때 "내 색"으로 추가했거나 할 일에 칠해 둔 색 값을 더한다.</summary>
    private IEnumerable<(string Key, Color Value)> LoadOld(AppState state) =>
        Defaults.Select(d => (d.Key, d.Value))
            .Concat((state.MyColors ?? []).Concat(state.Lists.SelectMany(l => l.Items).Select(i => i.Color)).SelectMany(hex => Load(hex, hex)));
}

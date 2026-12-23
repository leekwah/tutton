using System.Windows.Media;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>
/// 창 하나에서 보는 색 목록. 색은 모든 창이 함께 쓰는 <see cref="ColorList"/>에서 오고, 글자색만 이 창의 테마에 맞춰 정한다.
/// 할 일에는 색의 <see cref="TodoColor.Key"/>만 저장되므로, 색을 고치면 그 색을 쓰는 할 일이 모두 따라 바뀐다.
/// </summary>
public sealed class ColorPalette : ObservableObject
{
    private readonly ColorList _list;
    private List<TodoColor> _colors = [];
    private Color _surface = System.Windows.Media.Colors.White;

    public ColorPalette(ColorList list)
    {
        _list = list;
        Rebuild();
        list.Changed += OnListChanged;
    }

    /// <summary>창의 목록이 지워져서 더는 색이 바뀌는 것을 알 필요가 없을 때.</summary>
    public void Detach() => _list.Changed -= OnListChanged;

    /// <summary>테마가 바뀌어 할 일의 바탕색이 달라졌을 때. 고른 색은 그대로 두고 글자색만 새 바탕에 맞춘다. 저장할 것은 없다.</summary>
    public void UseSurface(Color surface)
    {
        if (surface == _surface)
            return;
        _surface = surface;
        _colors.Clear();
        Rebuild();
        Changed?.Invoke();
    }

    /// <summary>색이 추가되거나 바뀌거나 없어졌을 때. 할 일에 입힌 색을 다시 찾아야 한다.</summary>
    public event Action? Changed;

    public IReadOnlyList<TodoColor> Colors => _colors;

    public TodoColor? Find(string? key) => _colors.Find(c => c.Key == key);

    /// <summary>아직 목록에 넣지 않은 색. 만드는 동안 미리 보는 데 쓴다.</summary>
    public TodoColor Preview(Color color) => Make("", color);

    /// <summary>색을 추가한다. 같은 색이 이미 있으면 그것을 돌려준다.</summary>
    public TodoColor Add(Color color) => Find(_list.Add(color))!;

    public void Insert(int index, TodoColor color) => _list.Insert(index, color.Key, color.Value);

    public void Change(TodoColor color, Color value) => _list.Change(color.Key, value);

    /// <summary>색을 빼고 있던 자리를 돌려준다. 그 색을 쓰던 할 일은 MainViewModel이 정리한다.</summary>
    public int Remove(TodoColor color) => _list.Remove(color.Key);

    /// <summary>색이 목록의 몇 번째인지. 테마가 바뀌면 목록이 새로 만들어지므로 Key로 찾는다.</summary>
    public int IndexOf(TodoColor color) => _list.IndexOf(color.Key);

    public bool CanRestoreDefaults => _list.CanRestoreDefaults;

    public void RestoreDefaults() => _list.RestoreDefaults();

    private void OnListChanged()
    {
        Rebuild();
        OnPropertyChanged(nameof(CanRestoreDefaults));
        Changed?.Invoke();
    }

    /// <summary>바뀌지 않은 색은 쓰던 것을 그대로 써서, 그 색을 입힌 할 일이 다시 그려지지 않게 한다.</summary>
    private void Rebuild() =>
        _colors = [.. _list.Colors.Select(c => _colors.Find(old => old.Key == c.Key && old.Value == c.Value) ?? Make(c.Key, c.Value))];

    /// <summary>기본 색과 같은 값이면 이름과 글자색도 기본 색의 것을 쓴다. 그 글자색이 지금 바탕에서 읽히지 않거나 다른 색이면 읽히는 색을 찾는다.</summary>
    private TodoColor Make(string key, Color value)
    {
        var known = _list.Defaults.FirstOrDefault(d => d.Value == value);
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

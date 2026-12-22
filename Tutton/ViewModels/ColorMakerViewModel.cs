using System.Windows.Media;
using Tutton.Services;

namespace Tutton.ViewModels;

/// <summary>색을 만들거나 고치는 창의 값. 네모판, 색상 막대, 색 값 칸이 모두 같은 색을 가리키게 맞춘다.</summary>
public sealed class ColorMakerViewModel(ColorPalette palette) : ObservableObject
{
    private double _hue;
    private double _saturation;
    private double _darkness;
    private string _hex = "";
    private TodoColor? _color;

    /// <summary>색상 막대의 자리(0~1).</summary>
    public double Hue { get => _hue; set { if (Set(ref _hue, value)) Mix(); } }

    /// <summary>네모판의 가로 자리(0~1). 오른쪽일수록 선명하다.</summary>
    public double Saturation { get => _saturation; set { if (Set(ref _saturation, value)) Mix(); } }

    /// <summary>네모판의 세로 자리(0~1). 아래일수록 어둡다.</summary>
    public double Darkness { get => _darkness; set { if (Set(ref _darkness, value)) Mix(); } }

    /// <summary>색 값 칸의 글자. 다 적기 전에는 색 값이 아닐 수 있고, 그동안은 마지막 색이 그대로 남는다.</summary>
    public string Hex
    {
        get => _hex;
        set
        {
            if (Set(ref _hex, value) && ColorMath.TryParse(value, out var color))
                Show(color);
        }
    }

    /// <summary>지금 만든 색. 미리 보는 할 일에 입힌다.</summary>
    public TodoColor? Color
    {
        get => _color;
        private set => Set(ref _color, value);
    }

    /// <summary>네모판의 바탕이 되는, 가장 선명한 색.</summary>
    public Brush PureHue => new SolidColorBrush(ColorMath.FromHsv(_hue, 1, 1));

    /// <summary>이 색에서 시작한다.</summary>
    public void Start(Color color)
    {
        Show(color);
        _hex = ColorMath.ToHex(color);
        OnPropertyChanged(nameof(Hex));
    }

    /// <summary>판이나 막대를 움직였을 때.</summary>
    private void Mix()
    {
        Color = palette.Preview(ColorMath.FromHsv(_hue, _saturation, 1 - _darkness));
        _hex = ColorMath.ToHex(Color.Value);
        OnPropertyChanged(nameof(Hex));
        OnPropertyChanged(nameof(PureHue));
    }

    /// <summary>색 값을 적었을 때. 판과 막대를 옮기되, 적고 있는 글자는 건드리지 않는다.</summary>
    private void Show(Color color)
    {
        var (hue, saturation, value) = ColorMath.ToHsv(color);
        (_hue, _saturation, _darkness) = (hue, saturation, 1 - value);
        Color = palette.Preview(color);
        OnPropertyChanged(nameof(Hue));
        OnPropertyChanged(nameof(Saturation));
        OnPropertyChanged(nameof(Darkness));
        OnPropertyChanged(nameof(PureHue));
    }
}

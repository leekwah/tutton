using System.Globalization;
using System.Windows.Media;

namespace Tutton.Services;

/// <summary>색을 만들 때 쓰는 순수 계산. 색 값 읽기, 색상과 선명함과 밝기로 나누기, 읽히는 글자색 찾기.</summary>
public static class ColorMath
{
    /// <summary>웹 접근성 지침(WCAG)이 보통 크기의 글자에 권하는 가장 낮은 명도 대비.</summary>
    private const double ReadableContrast = 4.5;

    /// <summary>"#5DAFA0"이나 "5dafa0"을 읽는다.</summary>
    public static bool TryParse(string? text, out Color color)
    {
        color = default;
        var digits = text?.Trim().TrimStart('#');
        if (digits?.Length != 6 || !int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var rgb))
            return false;
        color = Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        return true;
    }

    public static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    // ───────── HSV: 색 고르는 판의 좌표 ─────────
    // 셋 다 0~1이다. 색상(Hue)은 0에서 빨강으로 시작해 한 바퀴 돌아 1에서 다시 빨강이 된다.

    public static Color FromHsv(double hue, double saturation, double value)
    {
        return Color.FromRgb(Channel(5), Channel(3), Channel(1));

        byte Channel(int n)
        {
            var k = (n + hue * 6) % 6;
            return ToByte(value - value * saturation * Math.Clamp(Math.Min(k, 4 - k), 0, 1));
        }
    }

    public static (double Hue, double Saturation, double Value) ToHsv(Color color)
    {
        var (r, g, b) = (color.R / 255d, color.G / 255d, color.B / 255d);
        var max = Math.Max(r, Math.Max(g, b));
        var range = max - Math.Min(r, Math.Min(g, b));
        if (range == 0)
            return (0, 0, max);
        var sixth = max == r ? (g - b) / range : max == g ? 2 + (b - r) / range : 4 + (r - g) / range;
        return ((sixth + 6) % 6 / 6, range / max, max);
    }

    // ───────── 읽히는 글자색 ─────────

    /// <summary>
    /// 바탕에서 이미 잘 읽히면 그대로, 아니면 같은 계열로 읽힐 만큼만 밝기를 바꾼 색. 밝은 바탕에서는 진하게, 어두운 바탕에서는 밝게 한다.
    /// 사람이 느끼는 밝기에 맞춘 OKLab에서 밝기(L)만 바꾸기 때문에 색의 느낌이 덜 변한다.
    /// </summary>
    public static Color Readable(Color color, Color background)
    {
        if (IsReadable(color, background))
            return color;
        // 흰색과 검은색 중 바탕과 더 멀리 떨어진 쪽으로 간다.
        var end = Contrast(Colors.White, background) > Contrast(Colors.Black, background) ? Colors.White : Colors.Black;
        var step = end == Colors.White ? 0.005 : -0.005;
        var (lightness, a, b) = ToOklab(color);
        for (; lightness is > 0 and < 1; lightness += step)
        {
            var candidate = FromOklab(lightness, a, b);
            if (IsReadable(candidate, background))
                return candidate;
        }
        return end;
    }

    public static bool IsReadable(Color color, Color background) => Contrast(color, background) >= ReadableContrast;

    public static double Contrast(Color one, Color other)
    {
        var (x, y) = (Luminance(one), Luminance(other));
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(Color c) => 0.2126 * ToLinear(c.R) + 0.7152 * ToLinear(c.G) + 0.0722 * ToLinear(c.B);

    // OKLab의 숫자는 만든 사람이 공개한 값이다. https://bottosson.github.io/posts/oklab/
    private static (double L, double A, double B) ToOklab(Color c)
    {
        var (r, g, b) = (ToLinear(c.R), ToLinear(c.G), ToLinear(c.B));
        var l = Math.Cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b);
        var m = Math.Cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b);
        var s = Math.Cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b);
        return (0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
            1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
            0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s);
    }

    /// <summary>화면이 낼 수 없는 색이면 낼 수 있을 때까지 선명함(a, b)을 줄인다.</summary>
    private static Color FromOklab(double lightness, double a, double b)
    {
        for (var vivid = 1.0; vivid > 0; vivid -= 0.02)
        {
            var (red, green, blue) = Linear(a * vivid, b * vivid);
            if (IsVisible(red) && IsVisible(green) && IsVisible(blue))
                return Color.FromRgb(FromLinear(red), FromLinear(green), FromLinear(blue));
        }
        var gray = FromLinear(Math.Pow(lightness, 3));
        return Color.FromRgb(gray, gray, gray);

        static bool IsVisible(double v) => v is >= -0.0005 and <= 1.0005;

        (double R, double G, double B) Linear(double x, double y)
        {
            var l = Math.Pow(lightness + 0.3963377774 * x + 0.2158037573 * y, 3);
            var m = Math.Pow(lightness - 0.1055613458 * x - 0.0638541728 * y, 3);
            var s = Math.Pow(lightness - 0.0894841775 * x - 1.2914855480 * y, 3);
            return (4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
                -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
                -0.0041960863 * l - 0.7034186147 * m + 1.7076147010 * s);
        }
    }

    // 색 값 0~255는 빛의 양에 비례하지 않는다. 섞거나 비교하는 계산은 빛의 양으로 바꿔서 한다.
    private static double ToLinear(byte channel)
    {
        var v = channel / 255d;
        return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    private static byte FromLinear(double v) => ToByte(v <= 0.0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055);

    private static byte ToByte(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
}

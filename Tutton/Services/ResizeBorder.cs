using System.Windows;

namespace Tutton.Services;

/// <summary>끌어서 크기를 바꾸는 테두리의 어느 부분인지. 값은 Win32가 WM_NCHITTEST의 답으로 정해 둔 HT* 숫자다.</summary>
public enum ResizeEdge
{
    None = 0,
    Left = 10,
    Right = 11,
    Top = 12,
    TopLeft = 13,
    TopRight = 14,
    Bottom = 15,
    BottomLeft = 16,
    BottomRight = 17,
}

/// <summary>마우스가 카드의 가장자리에 있는지 판단하는 순수 계산. 화면 API를 부르지 않는다.</summary>
public static class ResizeBorder
{
    /// <summary>보이는 가장자리에서 바깥쪽으로 잡히는 폭. MainWindow.xaml의 ResizeGrip이 같은 만큼 튀어나와 있다.</summary>
    public const double Outside = 6;

    /// <summary>안쪽으로 잡히는 폭. 가장자리에서 4만큼 떨어진 스크롤바를 가리지 않도록 좁게 둔다.</summary>
    public const double Inside = 3;

    /// <param name="point">카드의 왼쪽 위를 (0, 0)으로 한 위치</param>
    /// <param name="card">눈에 보이는 카드의 크기</param>
    /// <param name="radius">카드 모서리의 둥근 정도. 모서리로 잡히는 길이로도 쓴다.</param>
    public static ResizeEdge HitTest(Point point, Size card, double radius)
    {
        var distance = DistanceToEdge(point, card, radius);
        if (distance is < -Inside or > Outside)
            return ResizeEdge.None;

        var left = point.X < radius;
        var right = point.X > card.Width - radius;
        var top = point.Y < radius;
        var bottom = point.Y > card.Height - radius;
        return (left, right, top, bottom) switch
        {
            (true, _, true, _) => ResizeEdge.TopLeft,
            (_, true, true, _) => ResizeEdge.TopRight,
            (true, _, _, true) => ResizeEdge.BottomLeft,
            (_, true, _, true) => ResizeEdge.BottomRight,
            (true, _, _, _) => ResizeEdge.Left,
            (_, true, _, _) => ResizeEdge.Right,
            (_, _, true, _) => ResizeEdge.Top,
            _ => ResizeEdge.Bottom,
        };
    }

    /// <summary>둥근 사각형의 테두리까지의 거리. 안쪽이면 음수다. 네모로 계산하면 둥근 모서리에서 보이는 곡선과 어긋난다.</summary>
    private static double DistanceToEdge(Point point, Size card, double radius)
    {
        // 네 모서리가 대칭이므로 가운데를 기준으로 접어서 한 모서리만 계산한다.
        var x = Math.Abs(point.X - card.Width / 2) - (card.Width / 2 - radius);
        var y = Math.Abs(point.Y - card.Height / 2) - (card.Height / 2 - radius);
        var outside = new Vector(Math.Max(x, 0), Math.Max(y, 0)).Length;
        return outside + Math.Min(Math.Max(x, y), 0) - radius;
    }
}

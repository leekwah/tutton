namespace TodoList.Services;

/// <summary>실제 화면 픽셀 단위의 사각형.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

/// <summary>창이 보이는 곳에 있는지 판단하는 순수 계산. 화면 API를 부르지 않는다.</summary>
public static class WindowPlacement
{
    /// <summary>
    /// 잡고 끌 수 있는 제목줄이 충분히 보이면 그대로 두고, 아니면 가장 가까운 작업 영역 안으로 옮긴다.
    /// 일부러 화면 가장자리에 살짝 걸쳐 둔 창은 건드리지 않기 위해 제목줄만 본다.
    /// </summary>
    public static PixelRect EnsureVisible(PixelRect card, int titleHeight, IReadOnlyList<PixelRect> workAreas)
    {
        if (workAreas.Count == 0)
            return card;

        foreach (var area in workAreas)
        {
            var width = Math.Min(card.Right, area.Right) - Math.Max(card.X, area.X);
            var height = Math.Min(card.Y + titleHeight, area.Bottom) - Math.Max(card.Y, area.Y);
            if (width >= card.Width / 3 && height >= titleHeight / 2)
                return card;
        }

        var nearest = workAreas.MinBy(a => Distance(card, a));
        return card with
        {
            X = Clamp(card.X, nearest.X, nearest.Right - card.Width),
            Y = Clamp(card.Y, nearest.Y, nearest.Bottom - card.Height),
        };
    }

    // 창이 작업 영역보다 크면 max < min이 된다. 그때는 왼쪽 위를 맞춘다.
    private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(value, max));

    private static long Distance(PixelRect card, PixelRect area)
    {
        long cx = card.X + card.Width / 2, cy = card.Y + card.Height / 2;
        var dx = Math.Max(0, Math.Max(area.X - cx, cx - area.Right));
        var dy = Math.Max(0, Math.Max(area.Y - cy, cy - area.Bottom));
        return dx * dx + dy * dy;
    }
}

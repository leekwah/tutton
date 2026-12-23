namespace Tutton.Services;

/// <summary>실제 화면 픽셀 단위의 사각형.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

/// <summary>창을 어디에 어떤 크기로 둘지 정하는 순수 계산. 화면 API를 부르지 않는다.</summary>
public static class WindowPlacement
{
    /// <summary>
    /// 잡고 끌 수 있는 제목줄이 충분히 보이면 그대로 두고, 아니면 가장 가까운 작업 영역 안으로 옮긴다.
    /// 일부러 화면 가장자리에 살짝 걸쳐 둔 창은 건드리지 않기 위해 제목줄만 본다.
    /// 작업 영역보다 큰 창은 가장자리를 잡을 수 있도록 그 크기로 줄인다.
    /// </summary>
    public static PixelRect EnsureVisible(PixelRect card, int titleHeight, IReadOnlyList<PixelRect> workAreas)
    {
        if (workAreas.Count == 0)
            return card;

        var nearest = workAreas.MinBy(a => Distance(card, a));
        var fitted = card with { Width = Math.Min(card.Width, nearest.Width), Height = Math.Min(card.Height, nearest.Height) };

        foreach (var area in workAreas)
        {
            if (fitted != card)
                break;
            var width = Math.Min(card.Right, area.Right) - Math.Max(card.X, area.X);
            var height = Math.Min(card.Y + titleHeight, area.Bottom) - Math.Max(card.Y, area.Y);
            if (width >= card.Width / 3 && height >= titleHeight / 2)
                return card;
        }

        return fitted with
        {
            X = Clamp(card.X, nearest.X, nearest.Right - fitted.Width),
            Y = Clamp(card.Y, nearest.Y, nearest.Bottom - fitted.Height),
        };
    }

    /// <summary>
    /// 오른쪽 아래를 움직여 크기를 바꾼다. 커지다가 작업 영역의 끝에 닿으면 넘치는 만큼 왼쪽이나 위로 옮긴다.
    /// 창이 처음에 화면 오른쪽 끝에 놓이므로, 옮기지 않으면 키보드로 키울 때 화면 밖으로 커진다.
    /// </summary>
    public static PixelRect Resize(PixelRect card, int dx, int dy, int minWidth, int minHeight, PixelRect workArea)
    {
        var (x, width) = ResizeAxis(card.X, card.Width, dx, minWidth, workArea.X, workArea.Right);
        var (y, height) = ResizeAxis(card.Y, card.Height, dy, minHeight, workArea.Y, workArea.Bottom);
        return new PixelRect(x, y, width, height);
    }

    /// <summary>
    /// 새 창을 놓을 자리. 누른 창의 옆, 다른 창들의 옆 중에서 비어 있는 가장 가까운 곳이다.
    /// 빈 곳이 없으면 누른 창에서 조금씩 비껴 겹쳐서, 뒤에 있는 창의 제목줄이 보이게 한다.
    /// </summary>
    /// <param name="card">누른 창. 새 창도 크기가 같다.</param>
    /// <param name="others">화면에 있는 나머지 창들.</param>
    public static PixelRect Beside(PixelRect card, IReadOnlyList<PixelRect> others, int gap, int step, PixelRect workArea)
    {
        PixelRect[] all = [card, .. others];
        var free = all.SelectMany(o => new[] { o.Right + gap, o.X - gap - card.Width })
            .Select(x => card with { X = x })
            .Where(c => Contains(workArea, c) && !all.Any(o => Overlaps(o, c)))
            .OrderBy(c => Math.Abs(c.X - card.X));
        foreach (var place in free)
            return place;

        var shifted = card;
        for (var n = 1; n <= 20; n++)
        {
            shifted = card with
            {
                X = Clamp(card.X + n * step, workArea.X, workArea.Right - card.Width),
                Y = Clamp(card.Y + n * step, workArea.Y, workArea.Bottom - card.Height),
            };
            if (!all.Any(o => Math.Abs(o.X - shifted.X) < step / 2 && Math.Abs(o.Y - shifted.Y) < step / 2))
                break;
        }
        return shifted;
    }

    private static bool Contains(PixelRect area, PixelRect c) =>
        c.X >= area.X && c.Y >= area.Y && c.Right <= area.Right && c.Bottom <= area.Bottom;

    private static bool Overlaps(PixelRect a, PixelRect b) =>
        a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

    private static (int Start, int Length) ResizeAxis(int start, int length, int delta, int min, int areaStart, int areaEnd)
    {
        if (delta == 0)
            return (start, length);
        var max = Math.Max(length, areaEnd - areaStart);
        var resized = Clamp(length + delta, min, max);
        // 원래 화면 밖에 걸쳐 있던 부분까지 끌어들이지 않도록 이번에 커진 만큼만 옮긴다.
        var overflow = start + resized - areaEnd;
        return (start - Clamp(overflow, 0, Math.Max(0, resized - length)), resized);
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

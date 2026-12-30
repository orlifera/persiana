namespace Persiana.Core;

/// A rectangle in real pixels.
public readonly record struct Box(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
    public static Box Around(IEnumerable<Box> all) { var l = all.ToList(); int x = l.Min(b => b.X), y = l.Min(b => b.Y); return new(x, y, l.Max(b => b.Right) - x, l.Max(b => b.Bottom) - y); }

    /// Whether the others together leave next to nothing of it in sight. It looks at a grid of points.
    public bool Covered(IReadOnlyList<Box> others)
    {
        for (int i = 0; i < 24; i++) for (int j = 0; j < 14; j++)
        {
            int x = X + (2 * i + 1) * Width / 48, y = Y + (2 * j + 1) * Height / 28;
            if (!others.Any(o => x >= o.X && x < o.Right && y >= o.Y && y < o.Bottom)) return false;
        }
        return true;
    }
}

/// How Windows lays a picture on the desktop, with the numbers Windows uses.
public enum Fit { Center = 0, Tile = 1, Stretch = 2, Fit = 3, Fill = 4, Span = 5 }

public static class Fitting
{
    /// Where a picture of this size goes, counted from the corner of `screen`. `all` is the whole desktop, over every display.
    /// Tiles repeat from there to the right and down.
    public static Box Place(Fit fit, int width, int height, Box screen, Box all)
    {
        switch (fit)
        {
            case Fit.Center: return new(Half(screen.Width - width), Half(screen.Height - height), width, height);
            case Fit.Tile: return new(0, 0, width, height);
            case Fit.Stretch: return new(0, 0, screen.Width, screen.Height);
            case Fit.Span: { var b = Scaled(width, height, all, Math.Max); return b with { X = b.X + all.X - screen.X, Y = b.Y + all.Y - screen.Y }; }
            default: return Scaled(width, height, screen, fit == Fit.Fit ? Math.Min : Math.Max);
        }
    }
    static int Half(int n) => (int)Math.Floor(n / 2.0);
    static Box Scaled(int width, int height, Box into, Func<double, double, double> pick)
    {
        double k = pick((double)into.Width / width, (double)into.Height / height); int w = (int)Math.Round(width * k), h = (int)Math.Round(height * k);
        // Of a picture that is too tall, Windows cuts one third at the top and two at the bottom.
        return new(Half(into.Width - w), h > into.Height ? (into.Height - h) / 3 : Half(into.Height - h), w, h);
    }
}

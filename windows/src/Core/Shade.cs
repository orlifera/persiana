using System;
using System.Numerics;
using V = System.Numerics.Vector<float>;

namespace Persiana.Core;

/// Light through a window onto the wallpaper: shade darkens it, light warms it a little. This is the Mac app's Metal
/// shader (Sources/Services/Shade.swift) line by line, but for the processor, several pixels at a time.
/// Pictures are 32 bits per pixel, blue first, as Windows wants them.
public sealed class Shade
{
    public readonly record struct Values(float Time, float Strength, float Softness, float Lean, float Stretch, float Place, float Warmth, int Pattern)
    {
        /// Whether nobody could see the difference. Leaves also move with the time.
        public bool Near(Values o)
        {
            static bool Same(float a, float b) => MathF.Abs(a - b) < 2e-4f;
            return Pattern == o.Pattern && Same(Strength, o.Strength) && Same(Softness, o.Softness) && Same(Lean, o.Lean) && Same(Stretch, o.Stretch) && Same(Place, o.Place) && Same(Warmth, o.Warmth);
        }
    }
    struct Leaf { public float X, Y, Cos, Sin, Len, Reach; }
    const float W = .56f, H = .43f;
    const int Tile = 64;
    static readonly int step = Vector<float>.Count;
    static readonly V count = new(Counting());

    readonly int width, height, tiles;
    readonly float[] lit, shade; readonly uint[] back, front;
    readonly bool[] now; readonly bool[] before;
    readonly Leaf[] leaves = new Leaf[39];
    Values u;

    public Shade(int width, int height)
    {
        this.width = width; this.height = height; tiles = (width + Tile - 1) / Tile; int n = tiles * Tile;
        lit = new float[n]; shade = new float[n]; back = new uint[n]; front = new uint[n]; now = new bool[tiles]; before = new bool[tiles * height];
    }
    static float[] Counting() { var a = new float[Vector<float>.Count]; for (int i = 0; i < a.Length; i++) a[i] = i; return a; }

    /// The whole picture. Both have width x height pixels.
    public void Paint(Values values, ReadOnlySpan<uint> wall, Span<uint> result)
    {
        u = values; Grow();
        for (int y = 0; y < height; y++)
        {
            Array.Clear(now); if (u.Pattern > 1) Leaves(y);
            now.CopyTo(before, y * tiles);
            Row(y, 0, width, wall, result);
        }
    }
    /// Only what the leaves have changed since the last picture of the same light. Tells which rectangles it painted.
    public void Move(float time, ReadOnlySpan<uint> wall, Span<uint> result, Action<int, int, int, int> painted)
    {
        u = u with { Time = time }; Grow();
        for (int top = 0; top < height; top += Tile)
        {
            int first = tiles, last = -1, end = Math.Min(height, top + Tile);
            for (int y = top; y < end; y++)
            {
                Array.Clear(now); Leaves(y);
                for (int t = 0; t < tiles; t++)
                {
                    bool was = before[y * tiles + t]; before[y * tiles + t] = now[t]; if (!was && !now[t]) continue;
                    Row(y, t * Tile, Math.Min(width, (t + 1) * Tile), wall, result); first = Math.Min(first, t); last = Math.Max(last, t);
                }
            }
            if (last >= 0) painted(first * Tile, top, Math.Min(width, (last + 1) * Tile), end);
        }
    }

    static float Mix(float a, float b, float t) => a + (b - a) * t;
    static float Smooth(float a, float b, float x) { float t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    static V Smooth(float a, float b, V x) { var t = Vector.Min(Vector.Max((x - new V(a)) * (1 / (b - a)), V.Zero), V.One); return t * t * (new V(3) - t * 2); }
    static float Band(float x, float a, float b, float s) => Smooth(a - s, a + s, x) * (1 - Smooth(b - s, b + s, x));
    static V Band(V x, float a, float b, float s) => Smooth(a - s, a + s, x) * (V.One - Smooth(b - s, b + s, x));
    static float Fract(float x) => x - MathF.Floor(x);
    static V Fract(V x) => x - Vector.Floor(x);
    static float Hash(float x, float y) { x = Fract(x * 123.34f); float d = x * (x + 45.32f) + y * (y + 45.32f); return Fract((x + d) * (y + d)); }

    float Down(int y) => (y + .5f) / height;
    float Wide => (float)width / height;
    /// The further down the wall, the further from the window, the softer the edge.
    float Soft(float down) => Mix(.004f, .055f, u.Softness) * (.6f + 1.1f * down);
    // From the wall back to the window: undo the lean, the stretch and the shift. Across is a line: slope times pixel plus start.
    float Slope => Wide / width;
    float Start(float down) => (-.5f - u.Place) * Wide + (down - .5f) * u.Lean;

    void Row(int y, int x0, int x1, ReadOnlySpan<uint> wall, Span<uint> result)
    {
        float down = Down(y), qy = (down - .5f) / u.Stretch, s = Soft(down), slope = Slope, start = Start(down), across = Band(qy, -H, H, s);
        bool blind = u.Pattern < 1;
        if (blind)          // one tall window, slats and two cords
        {
            const float n = 15; float t = (qy + H) / (2 * H) * n, e = s / (2 * H) * n;
            across *= Mix(Band(Fract(t), .27f, .97f, MathF.Min(e, .34f)), .70f, Smooth(.22f, .5f, e));
        }
        else across *= 1 - Band(qy, -.014f, .014f, s);   // six panes

        wall.Slice(y * width + x0, x1 - x0).CopyTo(back.AsSpan(x0));
        float w = MathF.Max(0, u.Warmth), m = MathF.Max(0, -u.Warmth), power = u.Strength, shine = Mix(.10f, .24f, MathF.Abs(u.Warmth));
        float sr = Mix(1, .62f, m), sg = Mix(Mix(.97f, .66f, w), .76f, m), sb = Mix(Mix(.90f, .34f, w), 1, m);
        float dr = Mix(.03f, .10f, w), dg = Mix(.035f, .04f, w), db = Mix(.07f, .05f, w);
        float gy = Fract((y + .5f) * 456.21f); float gyy = gy * (gy + 45.32f);
        bool dark = across == 0, moving = u.Pattern > 1;
        var bytes = new Vector<uint>(255);
        for (int x = x0; x < x1; x += step)
        {
            var px = count + new V(x + .5f); var light = V.Zero;
            if (!dark)
            {
                var q = px * slope + new V(start); light = Band(q, -W, W, s) * across;
                for (int i = -1; i < 2; i += 2)
                    light *= blind ? V.One - Band(q, i * W * .55f - .004f, i * W * .55f + .004f, s * .7f) * .75f : V.One - Band(q, i * W / 3 - .014f, i * W / 3 + .014f, s);
                if (moving) light *= V.One - new V(shade, x) * .9f;
            }
            V shadeA = (V.One - light) * (power * .58f), sunA = light * (power * shine), a = shadeA + sunA, keep = V.One - a;
            // A grain of less than one step of colour, so that soft shades have no stripes.
            var gx = Fract(px * 123.34f); var d = gx * (gx + new V(45.32f)) + new V(gyy); var grain = (Fract((gx + d) * (new V(gy) + d)) - new V(.5f)) * a;
            var old = new Vector<uint>(back, x);
            Vector<uint> Channel(int shift, float sun, float night)
            {
                var c = Vector.Max(V.Zero, (shadeA * night + sunA * sun) * 255 + grain) + Vector.ConvertToSingle(Vector.AsVectorInt32((old >> shift) & bytes)) * keep + new V(.5f);
                return Vector.AsVectorUInt32(Vector.ConvertToInt32(Vector.Min(c, new V(255)))) << shift;
            }
            (Channel(16, sr, dr) | Channel(8, sg, dg) | Channel(0, sb, db) | new Vector<uint>(0xFF000000)).CopyTo(front, x);
        }
        front.AsSpan(x0, x1 - x0).CopyTo(result.Slice(y * width + x0));
    }

    /// fract((b * 3.7 + 1) * 456.21) for the three branches, as Metal rounds it. Rounded otherwise, every leaf hangs differently.
    static readonly float[] rows = [.20999146f, .18701158f, .16406237f];
    /// Where the leaves of the branch hang at this moment.
    void Grow()
    {
        if (u.Pattern < 2) return;
        for (int b = 0; b < 3; b++) for (int n = 0; n < 13; n++)
        {
            float k = n / 12f, r = Hash(n, rows[b]), sway = .012f * MathF.Sin(u.Time * .5f + k * 2 + b) + .006f * MathF.Sin(u.Time * 1.1f + n);
            float angle = (n % 2 == 0 ? .75f : -.95f) + (r - .5f) * .7f + sway * 7 + .5f, len = .062f + .03f * r;
            leaves[b * 13 + n] = new() { X = W * (1.1f - k * (1.25f + .25f * b)), Y = -H * (1.05f - b * .42f) + k * k * (.34f + .12f * b) + sway * k * 2, Cos = MathF.Cos(angle), Sin = MathF.Sin(angle), Len = len, Reach = 2 * len + .08f };
        }
    }
    /// The shadows of the leaves in one row. A leaf is looked at only where it can be.
    void Leaves(int y)
    {
        Array.Clear(shade); float down = Down(y), qy = (down - .5f) / u.Stretch, s = Soft(down), slope = Slope, start = Start(down);
        if (Band(qy, -H, H, s) == 0) return;
        foreach (ref readonly var l in leaves.AsSpan())
        {
            float dy = qy - l.Y; if (MathF.Abs(dy) > l.Reach) continue;
            // Inside the leaf's own frame, along = Cos * dx + a and side = -Sin * dx + b.
            float a = l.Sin * dy + l.Len * .9f, b = l.Cos * dy, thick = .024f + .8f * s, from = -W - s, to = W + s; from -= l.X; to -= l.X;
            Narrow(l.Cos, a, l.Len, ref from, ref to); Narrow(-l.Sin, b, thick, ref from, ref to); if (from > to) continue;
            int x0 = Math.Max(0, (int)MathF.Floor((from + l.X - start) / slope - .5f)), x1 = Math.Min(width - 1, (int)MathF.Ceiling((to + l.X - start) / slope - .5f)); if (x0 > x1) continue;
            for (int t = x0 / Tile; t <= x1 / Tile; t++) now[t] = true;
            float round = 1 / (l.Len * l.Len);
            for (int x = x0 / step * step; x <= x1; x += step)
            {
                var dx = (count + new V(x + .5f)) * slope + new V(start - l.X); V along = dx * l.Cos + new V(a), side = dx * -l.Sin + new V(b);
                var leaf = Vector.Abs(side) - (V.One - along * along * round) * .024f;   // a pointed oval
                var dark = Vector.ConditionalSelect(Vector.LessThanOrEqual(Vector.Abs(along), new V(l.Len)), Smooth(s * .8f, -s * .8f, leaf), V.Zero);
                Vector.Max(new V(shade, x), dark).CopyTo(shade, x);
            }
        }
    }
    /// Keeps only the part of from...to where |k * x + c| is at most r.
    static void Narrow(float k, float c, float r, ref float from, ref float to)
    {
        if (MathF.Abs(k) < 1e-6f) { if (MathF.Abs(c) > r) to = from - 1; return; }
        float a = (-r - c) / k, b = (r - c) / k; from = MathF.Max(from, MathF.Min(a, b)); to = MathF.Min(to, MathF.Max(a, b));
    }
}

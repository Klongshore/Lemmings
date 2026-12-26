namespace SproutlingTrek.Core;

/// <summary>What a single terrain pixel is made of.</summary>
public enum Material : byte
{
    Empty = 0,
    Earth = 1,
    Stone = 2,
    Plank = 3,
    Water = 4,
    Thorns = 5,
}

/// <summary>
/// The destructible level map. One cell per logical pixel.
/// </summary>
public sealed class Terrain
{
    private readonly Material[] _cells;

    public Terrain(int width, int height)
    {
        if (width <= 0 || height <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        Width = width;
        Height = height;
        _cells = new Material[width * height];
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>Bumped whenever terrain changes, so renderers can cache.</summary>
    public int Version { get; private set; }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public Material Get(int x, int y) => InBounds(x, y) ? _cells[y * Width + x] : Material.Empty;

    public void Set(int x, int y, Material m)
    {
        if (!InBounds(x, y)) return;
        _cells[y * Width + x] = m;
        Version++;
    }

    public bool IsSolid(int x, int y)
    {
        // Left and right edges of the map behave like walls; top and bottom are open.
        if (x < 0 || x >= Width) return y >= 0 && y < Height;
        var m = Get(x, y);
        return m is Material.Earth or Material.Stone or Material.Plank;
    }

    public bool IsDeadly(int x, int y)
    {
        var m = Get(x, y);
        return m is Material.Water or Material.Thorns;
    }

    public static bool IsDiggable(Material m) => m is Material.Earth or Material.Plank;

    /// <summary>Removes a diggable pixel. Returns false if the pixel is stone.</summary>
    public bool Dig(int x, int y)
    {
        var m = Get(x, y);
        if (m == Material.Stone) return false;
        if (IsDiggable(m)) Set(x, y, Material.Empty);
        return true;
    }

    /// <summary>Places a pixel only where there is nothing yet (used for planks).</summary>
    public void PlaceIfEmpty(int x, int y, Material m)
    {
        if (InBounds(x, y) && Get(x, y) is Material.Empty or Material.Water or Material.Thorns)
            Set(x, y, m);
    }

    // ---- Level authoring helpers -------------------------------------------------

    public void FillRect(int x, int y, int w, int h, Material m)
    {
        for (int yy = Math.Max(0, y); yy < Math.Min(Height, y + h); yy++)
            for (int xx = Math.Max(0, x); xx < Math.Min(Width, x + w); xx++)
                _cells[yy * Width + xx] = m;
        Version++;
    }

    public void FillEllipse(int cx, int cy, int rx, int ry, Material m)
    {
        for (int yy = cy - ry; yy <= cy + ry; yy++)
            for (int xx = cx - rx; xx <= cx + rx; xx++)
            {
                double dx = (xx - cx) / (double)Math.Max(1, rx);
                double dy = (yy - cy) / (double)Math.Max(1, ry);
                if (dx * dx + dy * dy <= 1.0 && InBounds(xx, yy)) _cells[yy * Width + xx] = m;
            }
        Version++;
    }

    /// <summary>Fills columns x0..x1 from top(x) down to bottom with the material.</summary>
    public void FillColumns(int x0, int x1, Func<int, int> top, int bottom, Material m)
    {
        for (int x = Math.Max(0, x0); x <= Math.Min(Width - 1, x1); x++)
        {
            int t = top(x);
            for (int y = Math.Max(0, t); y <= Math.Min(Height - 1, bottom); y++)
                _cells[y * Width + x] = m;
        }
        Version++;
    }

    /// <summary>Fills a convex or concave polygon (even-odd rule).</summary>
    public void FillPolygon(IReadOnlyList<(int X, int Y)> pts, Material m)
    {
        int minY = pts.Min(p => p.Y), maxY = pts.Max(p => p.Y);
        var xs = new List<double>();
        for (int y = Math.Max(0, minY); y <= Math.Min(Height - 1, maxY); y++)
        {
            xs.Clear();
            double sy = y + 0.5;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = pts[i];
                var b = pts[(i + 1) % pts.Count];
                if ((a.Y <= sy && b.Y > sy) || (b.Y <= sy && a.Y > sy))
                    xs.Add(a.X + (sy - a.Y) * (b.X - a.X) / (double)(b.Y - a.Y));
            }
            xs.Sort();
            for (int i = 0; i + 1 < xs.Count; i += 2)
                for (int x = (int)Math.Ceiling(xs[i] - 0.5); x <= (int)Math.Floor(xs[i + 1] - 0.5); x++)
                    if (x >= 0 && x < Width) _cells[y * Width + x] = m;
        }
        Version++;
    }

    /// <summary>Row of the first solid pixel at or below startY in column x, or Height if none.</summary>
    public int FirstSolidBelow(int x, int startY)
    {
        for (int y = Math.Max(0, startY); y < Height; y++)
            if (IsSolid(x, y)) return y;
        return Height;
    }

    public Material[] Snapshot() => (Material[])_cells.Clone();

    /// <summary>Puts back a map taken with <see cref="Snapshot"/>.</summary>
    public void Restore(Material[] cells)
    {
        if (cells.Length != _cells.Length) throw new ArgumentException("The map has the wrong size.", nameof(cells));
        cells.CopyTo(_cells, 0);
        Version++;
    }

    public bool SameAs(Material[] cells) => _cells.AsSpan().SequenceEqual(cells);
}

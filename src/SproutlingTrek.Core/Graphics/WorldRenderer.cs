namespace SproutlingTrek.Core.Graphics;

public sealed record ThemePalette(
    int SkyTop, int SkyBottom, int Hills, int HillsFar,
    int Earth, int EarthTop, int EarthTopDark, int Stone, int Water, int Thorns, bool Stars);

/// <summary>Draws the level (sky, terrain, doors and Sproutlings) into a canvas.</summary>
public sealed class WorldRenderer
{
    private readonly int[] _background;
    private readonly int[] _terrainLayer;
    private int _terrainVersion = -1;
    private readonly ThemePalette _pal;
    private readonly Terrain _terrain;

    public WorldRenderer(LevelDef level, Terrain terrain) : this(level.Theme, terrain) { }

    public WorldRenderer(Theme theme, Terrain terrain)
    {
        _terrain = terrain;
        _pal = PaletteFor(theme);
        _background = BuildBackground(theme, _pal, terrain.Width, terrain.Height);
        _terrainLayer = new int[terrain.Width * terrain.Height];
    }

    public static ThemePalette PaletteFor(Theme t) => t switch
    {
        Theme.Cavern => new(Canvas.Hex(0x0E0B18), Canvas.Hex(0x2A2042), Canvas.Hex(0x1E1830), Canvas.Hex(0x261E3A),
            Canvas.Hex(0x6E5A8A), Canvas.Hex(0x7FE0C2), Canvas.Hex(0x4AA88E), Canvas.Hex(0x5C6274), Canvas.Hex(0x3F7FD0), Canvas.Hex(0xB04A8A), false),
        Theme.Frost => new(Canvas.Hex(0x22406A), Canvas.Hex(0x9EC2E6), Canvas.Hex(0x5E7FA6), Canvas.Hex(0x7898BE),
            Canvas.Hex(0x9FB4CC), Canvas.Hex(0xF4FAFF), Canvas.Hex(0xCFE2F2), Canvas.Hex(0x66778E), Canvas.Hex(0x3C8AD8), Canvas.Hex(0x8C6AB8), true),
        Theme.Ember => new(Canvas.Hex(0x1E0A10), Canvas.Hex(0x7A2C1E), Canvas.Hex(0x3A1418), Canvas.Hex(0x521C1C),
            Canvas.Hex(0x7A4430), Canvas.Hex(0xE88A3A), Canvas.Hex(0xB0582A), Canvas.Hex(0x4C434E), Canvas.Hex(0xFF7A2A), Canvas.Hex(0xB02A3A), true),
        _ => new(Canvas.Hex(0x1B2550), Canvas.Hex(0x7E8FC4), Canvas.Hex(0x2E3D66), Canvas.Hex(0x4A5A8A),
            Canvas.Hex(0x7E5636), Canvas.Hex(0x7BCB4E), Canvas.Hex(0x4E9A35), Canvas.Hex(0x80889A), Canvas.Hex(0x3A86D8), Canvas.Hex(0x9A3A6A), true),
    };

    internal static uint Hash(int x, int y)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177;
            return h ^ (h >> 16);
        }
    }

    private static int[] BuildBackground(Theme theme, ThemePalette p, int w, int h)
    {
        var bg = new int[w * h];
        for (int y = 0; y < h; y++)
        {
            int sky = Canvas.Mix(p.SkyTop, p.SkyBottom, y / (double)h);
            for (int x = 0; x < w; x++) bg[y * w + x] = sky;
        }
        if (p.Stars)
        {
            for (int y = 0; y < h * 2 / 3; y++)
                for (int x = 0; x < w; x++)
                {
                    uint r = Hash(x, y) % 1000;
                    if (r < 3) bg[y * w + x] = Canvas.Mix(bg[y * w + x], Canvas.Hex(0xFFFFFF), r == 0 ? 0.9 : 0.45);
                }
        }
        // two layers of rolling silhouettes (or stalactites for caverns)
        for (int x = 0; x < w; x++)
        {
            if (theme == Theme.Cavern)
            {
                int drip = (int)(18 + 14 * Math.Sin(x * 0.11) + 10 * Math.Sin(x * 0.037 + 1) + (Hash(x / 3, 7) % 6));
                for (int y = 0; y < drip && y < h; y++) bg[y * w + x] = p.HillsFar;
                int floorTop = (int)(h - 40 + 10 * Math.Sin(x * 0.05) + 6 * Math.Sin(x * 0.13));
                for (int y = Math.Max(0, floorTop); y < h; y++) bg[y * w + x] = p.Hills;
            }
            else
            {
                int far = (int)(h - 90 + 18 * Math.Sin(x * 0.021 + 0.5) + 9 * Math.Sin(x * 0.067));
                for (int y = Math.Max(0, far); y < h; y++) bg[y * w + x] = p.HillsFar;
                int near = (int)(h - 55 + 14 * Math.Sin(x * 0.034 + 2) + 7 * Math.Sin(x * 0.091 + 1));
                for (int y = Math.Max(0, near); y < h; y++) bg[y * w + x] = p.Hills;
            }
        }
        if (theme == Theme.Meadow || theme == Theme.Frost)
        {
            // a soft moon
            int mx = w - 70, my = 34;
            for (int dy = -9; dy <= 9; dy++)
                for (int dx = -9; dx <= 9; dx++)
                {
                    int d2 = dx * dx + dy * dy;
                    if (d2 <= 81)
                    {
                        int i = (my + dy) * w + mx + dx;
                        bg[i] = Canvas.Mix(bg[i], Canvas.Hex(0xFFF6D8), d2 < 64 ? 0.95 : 0.5);
                    }
                }
        }
        return bg;
    }

    private void RebuildTerrainLayer()
    {
        var t = _terrain;
        int w = t.Width, h = t.Height;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var m = t.Get(x, y);
                int c = 0;
                uint n = Hash(x, y);
                switch (m)
                {
                    case Material.Earth:
                    {
                        bool open1 = !t.IsSolid(x, y - 1) && y > 0;
                        bool open2 = !t.IsSolid(x, y - 2) && y > 1;
                        bool open3 = !t.IsSolid(x, y - 3) && y > 2;
                        bool under = !t.IsSolid(x, y + 1) && y < h - 1;
                        if (open1) c = _pal.EarthTop;
                        else if (open2) c = (n & 3) == 0 ? _pal.EarthTop : _pal.EarthTopDark;
                        else if (open3 && (n & 1) == 0) c = _pal.EarthTopDark;
                        else
                        {
                            double f = 0.85 + (n % 100) / 100.0 * 0.3;
                            // gentle strata
                            f -= ((y / 7 + (int)(Hash(x / 9, y / 7) % 3)) % 4 == 0) ? 0.08 : 0;
                            c = Canvas.Shade(_pal.Earth, f);
                            if (n % 61 == 0) c = Canvas.Shade(_pal.Earth, 1.45);
                        }
                        if (under) c = Canvas.Shade(c, 0.7);
                        break;
                    }
                    case Material.Stone:
                    {
                        int row = y / 6;
                        int off = (row % 2) * 6;
                        bool mortar = y % 6 == 0 || (x + off) % 12 == 0;
                        double f = mortar ? 0.62 : 0.9 + (n % 20) / 100.0;
                        if (!mortar && ((y % 6) == 1 || (x + off) % 12 == 1)) f = 1.18;
                        c = Canvas.Shade(_pal.Stone, f);
                        break;
                    }
                    case Material.Plank:
                    {
                        c = (x % 6 == 0) ? Canvas.Shade(Sprites.Wood, 0.7) : Canvas.Shade(Sprites.Wood, 0.95 + (n % 10) / 100.0);
                        if (!t.IsSolid(x, y - 1)) c = Canvas.Shade(Sprites.Wood, 1.2);
                        break;
                    }
                    case Material.Thorns:
                    {
                        bool spike = ((x + (int)(n % 2)) % 4) < 2 || (y % 3 == 0 && (n & 1) == 0);
                        c = spike ? _pal.Thorns : Canvas.Shade(_pal.Thorns, 0.5);
                        if (!t.IsSolid(x, y - 1) && t.Get(x, y - 1) != Material.Thorns && x % 3 != 0) c = 0; // jagged top
                        break;
                    }
                }
                _terrainLayer[y * w + x] = c;
            }
        _terrainVersion = t.Version;
    }

    private const int SeedsPerBurst = 14;

    /// <summary>
    /// Seeds fly out, hang on the breeze and float down. A few take root as tiny flowers.
    /// Everything follows from the burst's age, so it stops when the game is paused.
    /// </summary>
    private void DrawSeeds(Canvas c, SeedBurst b, int age, int yOffset)
    {
        int fluff = Canvas.Hex(0xFFFFFF), seed = Canvas.Hex(0xC98C4B);
        double cx = b.X, cy = b.Y - 6;
        if (age < 5)
        {
            // the pop itself: a quick pale ring
            double r = 3 + age * 2.2;
            for (int a = 0; a < 40; a++)
                c.Blend((int)Math.Round(cx + r * Math.Cos(a * Math.PI / 20)), (int)Math.Round(cy + r * Math.Sin(a * Math.PI / 20)) + yOffset,
                    fluff, 0.8 - age * 0.14);
        }
        for (int i = 0; i < SeedsPerBurst; i++)
        {
            uint n = Hash(b.WalkerId * 31 + i, b.X + b.Y * 7);
            double angle = Math.PI * 2 * i / SeedsPerBurst + (n % 100) / 100.0 * 0.4;
            double reach = 9 + n % 12;
            double outward = 1 - Math.Exp(-age * 0.16);
            double drift = age * (0.10 + (n >> 8) % 10 * 0.012);
            double x = cx + Math.Cos(angle) * reach * outward + drift + Math.Sin(age * 0.17 + i) * 1.5;
            double y = cy + Math.Sin(angle) * reach * 0.8 * outward - 5 * outward + Math.Max(0, age - 12) * 0.55;
            int px = (int)Math.Round(x), py = (int)Math.Round(y);

            // Has it come down on something? Look for the first ground under the pop's height.
            int ground = _terrain.FirstSolidBelow(px, Math.Max(0, b.Y - 14));
            if (py < ground - 2 && !_terrain.IsSolid(px, py))
            {
                if (age > 90) continue; // blew away
                c.Set(px, py + yOffset, seed);
                c.Set(px, py - 1 + yOffset, fluff);
                c.Blend(px - 1, py - 2 + yOffset, fluff, 0.85);
                c.Blend(px + 1, py - 2 + yOffset, fluff, 0.85);
                c.Blend(px, py - 3 + yOffset, fluff, 0.6);
            }
        }
    }

    private void DrawFlower(Canvas c, SeedBurst b, int i, int age, int yOffset)
    {
        if (age <= 40) return;
        uint n = Hash(b.WalkerId * 17 + i, b.X);
        int x = b.X - 9 + i * 6 + (int)(n % 4);
        int ground = _terrain.FirstSolidBelow(x, Math.Max(0, b.Y - 6));
        if (ground >= _terrain.Height || ground > b.Y + 14 || _terrain.IsSolid(x, b.Y - 6)) return;
        for (int y = Math.Max(0, b.Y - 6); y < ground; y++)
            if (_terrain.IsDeadly(x, y)) return;
        int petals = (n % 3) switch { 0 => Canvas.Hex(0xFFE27A), 1 => Canvas.Hex(0xF58C9C), _ => Canvas.Hex(0xFFFFFF) };
        int height = Math.Min(4, (age - 40) / 6);
        for (int k = 1; k <= height; k++) c.Set(x, ground - k + yOffset, Sprites.LeafDark);
        if (height < 4) return;
        c.Set(x - 1, ground - 5 + yOffset, petals);
        c.Set(x + 1, ground - 5 + yOffset, petals);
        c.Set(x, ground - 6 + yOffset, petals);
        c.Set(x, ground - 4 + yOffset, petals);
        c.Set(x, ground - 5 + yOffset, Canvas.Hex(0xF2A541));
    }

    /// <summary>Sky and ground only, without doors or Sproutlings.</summary>
    public void DrawMap(Canvas c, int frame, int yOffset = 0)
    {
        if (_terrainVersion != _terrain.Version) RebuildTerrainLayer();
        int w = _terrain.Width, h = _terrain.Height;
        var px = c.Pixels;
        for (int y = 0; y < h; y++)
        {
            int dst = (y + yOffset) * c.Width;
            int src = y * w;
            for (int x = 0; x < w; x++)
            {
                int t = _terrainLayer[src + x];
                px[dst + x] = t != 0 ? t : _background[src + x];
            }
        }

        // animated water
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (_terrain.Get(x, y) != Material.Water) continue;
                bool surface = _terrain.Get(x, y - 1) != Material.Water;
                double wave = Math.Sin((x + frame * 0.6) * 0.35 + y * 0.5);
                int col = Canvas.Shade(_pal.Water, 0.8 + 0.12 * wave + (y % 2) * 0.04);
                if (surface) col = Canvas.Mix(_pal.Water, Canvas.Hex(0xFFFFFF), 0.45 + 0.2 * wave);
                int i = (y + yOffset) * c.Width + x;
                px[i] = Canvas.Mix(px[i], col, 0.85);
            }
    }

    public void Draw(Canvas c, World world, int frame, int yOffset = 0)
    {
        DrawMap(c, frame, yOffset);
        var lvl = world.Level;
        int open = Math.Min(5, world.Tick / 5);
        Sprites.DrawEntrance(c, lvl.Entrance.X, lvl.Entrance.Y + yOffset, open);
        Sprites.DrawExit(c, lvl.Exit.X, lvl.Exit.Y + yOffset, frame, lvl.Theme);

        foreach (var b in world.Bursts)
            for (int i = 0; i < 4; i++) DrawFlower(c, b, i, world.Tick - b.Tick, yOffset);
        foreach (var wk in world.Walkers)
            if (wk.IsActive) Sprites.DrawWalker(c, wk, frame);
        foreach (var b in world.Bursts) DrawSeeds(c, b, world.Tick - b.Tick, yOffset);
    }
}

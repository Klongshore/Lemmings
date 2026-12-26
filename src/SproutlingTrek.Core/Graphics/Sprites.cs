namespace SproutlingTrek.Core.Graphics;

/// <summary>
/// Hand-made pixel art for Sproutlings, doors and job icons. Everything faces right; it is mirrored for left.
/// Sprites are 7 wide; the walker's X is column 3 and its feet sit on the last row.
/// </summary>
public static class Sprites
{
    public static readonly int Body = Canvas.Hex(0x63D6B4);
    public static readonly int BodyDark = Canvas.Hex(0x2F8F7A);
    public static readonly int Leaf = Canvas.Hex(0x9BE84F);
    public static readonly int LeafDark = Canvas.Hex(0x4E9A2A);
    public static readonly int Eye = Canvas.Hex(0xFFFFFF);
    public static readonly int Pupil = Canvas.Hex(0x1B1B2A);
    public static readonly int Feet = Canvas.Hex(0xF2A541);
    public static readonly int Wood = Canvas.Hex(0xC98C4B);
    public static readonly int Cheek = Canvas.Hex(0xF58C9C);

    public static int Palette(char c) => c switch
    {
        'b' => Body,
        'd' => BodyDark,
        'g' => Leaf,
        'G' => LeafDark,
        'w' => Eye,
        'k' => Pupil,
        'f' => Feet,
        'p' => Wood,
        'c' => Cheek,
        'x' => Canvas.Hex(0x7A4E2A),
        's' => Canvas.Hex(0xBFE8FF),
        'W' => Canvas.Hex(0x4AA8E8),
        'r' => Canvas.Hex(0xE04848),
        'y' => Canvas.Hex(0xFFE27A),
        _ => Canvas.Hex(0xFF00FF),
    };

    // ---- Walk cycle (4 frames) -----------------------------------------------------
    private static readonly string[][] Walk =
    {
        new[] { "...g...", "..gG...", "...d...", "..bbb..", ".bbbwk.", ".bbbbb.", ".dbbbc.", "..ddd..", "..f.f.." },
        new[] { "....g..", "...Gg..", "...d...", "..bbb..", ".bbbwk.", ".bbbbb.", ".dbbbc.", "..ddd..", ".f...f." },
        new[] { "...g...", "..gG...", "...d...", "..bbb..", ".bbbwk.", ".bbbbb.", ".dbbbc.", "..ddd..", "..f.f.." },
        new[] { "..g....", "..gG...", "...d...", "..bbb..", ".bbbwk.", ".bbbbb.", ".dbbbc.", "..ddd..", "...ff.." },
    };

    private static readonly string[][] Fall =
    {
        new[] { "..g.g..", "...G...", "...d...", "..bbb..", ".bwbwb.", ".bkbkb.", "bdbbbdb", "..ddd..", "..f.f.." },
        new[] { ".g...g.", "..gGg..", "...d...", "..bbb..", ".bwbwb.", ".bkbkb.", "bdbbbdb", "..ddd..", "..f.f.." },
    };

    private static readonly string[] GlideCanopy =
    {
        "..ggggg..",
        ".gGgggGg.",
        "gGg.d.gGg",
        "g...d...g",
    };

    private static readonly string[][] Climb =
    {
        new[] { "....g..", "...gG..", "...d...", "...bbf.", "..bbwk.", "..bbbb.", "..dbbbf", "...dd..", "...f..." },
        new[] { "...g...", "...Gg..", "...d...", "...bb..", "..bbwkf", "..bbbb.", "..dbbb.", "...ddf.", "....f.." },
    };

    private static readonly string[][] Halt =
    {
        new[] { "...g...", "..gGg..", "...d...", "..bbb..", ".bwbwb.", "fbkbkbf", ".bbbbb.", "..ddd..", "..f.f.." },
        new[] { "...g...", "...Gg..", "...d...", "..bbb..", ".bwbwb.", "fbkbkbf", ".bbbbb.", "..ddd..", "..f.f.." },
    };

    private static readonly string[][] Plank =
    {
        new[] { "...g...", "..gG...", "...d...", "..bbb..", ".bbbwk.", ".bbbbbf", ".dbbppp", "..ddd..", "..f.f.." },
        new[] { "...g...", "..gG...", "...d...", "..bbb..", ".bbbwk.", ".bbbbb.", ".dbbbbf", "..ddppp", "..f.f.." },
    };

    private static readonly string[] Shrug =
        { "f..g..f", ".f.G.f.", "..fdf..", "..bbb..", ".bwbwb.", ".bkbkb.", ".bbbbb.", "..ddd..", "..f.f.." };

    private static readonly string[][] Burrow =
    {
        new[] { ".......", "...g...", "..gGd..", "..bbb..", ".bbbwk.", ".bbbbb.", "fdbbbdf", "x.ddd.x", "..f.f.." },
        new[] { ".......", "....g..", "...Gd..", "..bbb..", ".bbbwk.", "fbbbbbf", ".dbbbd.", ".xddd.x", "x.f.f.." },
    };

    private static readonly string[][] Tunnel =
    {
        new[] { "...g...", "..gG...", "...d...", "..bbb..", ".bbbwkf", ".bbbbbf", ".dbbbc.", "..ddd..", "..f.f.." },
        new[] { "..g....", "..gG...", "...d...", "..bbb.f", ".bbbwk.", ".bbbbb.", ".dbbbcf", "..ddd..", ".f...f." },
    };

    private static readonly string[][] Slope =
    {
        new[] { ".......", "..g....", "..Gd...", "..bbb..", ".bbbwk.", ".bbbbbf", ".dbbbc.", "..dddf.", "..f.f.." },
        new[] { ".......", "...g...", "..Gd...", "..bbb..", ".bbbwk.", ".bbbbb.", ".dbbbcf", "..ddd.f", ".f...f." },
    };

    private static readonly string[][] Splat =
    {
        new[] { ".......", ".......", ".......", "...g...", "..bbb..", ".bwbwb.", ".bbbbb.", "bdbbbdb", "fdddddf" },
        new[] { ".......", ".......", ".......", ".......", "...g...", ".bbbbb.", "bwbbbwb", "bbbbbbb", "fdddddf" },
        new[] { ".......", ".......", ".......", ".......", ".......", "....g..", ".bbbbb.", "bbbbbbb", "ddddddd" },
    };

    private static readonly string[] Drown =
        { ".......", ".......", "...g...", "..bbb..", ".bwbwb.", ".bkbkb.", "sbbbbbs", "s.s.s.s", "......." };

    // Eyes shut and holding its breath while the seed head grows.
    private static readonly string[] PuffedUp =
        { ".......", ".......", "...d...", "..bbb..", ".bbbbb.", ".bkbkb.", "fbcbcbf", "..ddd..", "..f.f.." };

    private static void DrawSeeding(Canvas c, Walker w)
    {
        int t = w.StateTicks;
        int shake = t > World.SeedingTicks - 10 ? (t % 2 == 0 ? 1 : -1) : 0;
        c.Sprite(w.X - 3 + shake, w.Y - 8, PuffedUp, Palette);
        int r = 1 + Math.Min(3, t / 5);
        int cx = w.X + shake, cy = w.Y - 7 - r;
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                int d2 = dx * dx + dy * dy;
                if (d2 > r * r + 1) continue;
                bool tip = d2 > (r - 1) * (r - 1);
                // a ball of fluff: bright tips with gaps between them
                c.Set(cx + dx, cy + dy, tip ? ((dx + dy) % 2 == 0 ? Eye : Canvas.Hex(0xBFE8FF)) : d2 <= 1 ? Wood : Canvas.Hex(0xE4F2E0));
            }
    }

    public static void DrawWalker(Canvas c, Walker w, int tick)
    {
        int left = w.X - 3;
        int top = w.Y - 8;
        bool flip = w.Dir < 0;
        string[] frame;
        switch (w.State)
        {
            case WalkerState.Falling:
                if (w.IsGlidingOpen)
                {
                    frame = Walk[0];
                    int sway = (w.Age / 6) % 2 == 0 ? 0 : 1;
                    c.Sprite(left - 1 + sway, top - 4, GlideCanopy, Palette, flip);
                    c.Sprite(left, top, frame.Skip(2).Prepend(".......").Prepend(".......").ToArray(), Palette, flip);
                    return;
                }
                frame = Fall[(w.Age / 2) % 2];
                break;
            case WalkerState.Walking:
                frame = Walk[(w.Age / 2) % 4];
                break;
            case WalkerState.Climbing:
            case WalkerState.ClimbingOver:
                frame = Climb[(w.Age / 3) % 2];
                break;
            case WalkerState.Halting:
                frame = Halt[(w.Age / 8) % 2];
                break;
            case WalkerState.Planking:
                frame = Plank[(w.StateTicks % World.PlankEveryTicks) < 5 ? 0 : 1];
                break;
            case WalkerState.Shrugging:
                frame = Shrug;
                break;
            case WalkerState.Burrowing:
                frame = Burrow[(w.StateTicks / 2) % 2];
                break;
            case WalkerState.Tunneling:
                frame = Tunnel[(w.StateTicks / 2) % 2];
                break;
            case WalkerState.Sloping:
                frame = Slope[(w.StateTicks / 3) % 2];
                break;
            case WalkerState.Splatting:
                frame = Splat[Math.Min(2, w.StateTicks / 4)];
                break;
            case WalkerState.Drowning:
                frame = Drown;
                top += Math.Min(8, w.StateTicks / 2);
                break;
            case WalkerState.Seeding:
                DrawSeeding(c, w);
                return;
            case WalkerState.Exiting:
                DrawExiting(c, w);
                return;
            default:
                return;
        }
        c.Sprite(left, top, frame, Palette, flip);
    }

    private static void DrawExiting(Canvas c, Walker w)
    {
        // Shrink into the doorway with a little sparkle.
        int t = w.StateTicks;
        var frame = Walk[0];
        int rowsToSkip = Math.Min(8, t);
        var clipped = frame.Skip(rowsToSkip).ToArray();
        c.Sprite(w.X - 3, w.Y - 8 + rowsToSkip, clipped, Palette, w.Dir < 0);
        int spark = Canvas.Hex(0xFFF3A0);
        c.Set(w.X - 4 + (t % 3), w.Y - 10 + t % 4, spark);
        c.Set(w.X + 3 - (t % 2), w.Y - 6 - t % 3, spark);
    }

    // ---- Doors -------------------------------------------------------------------------

    /// <summary>A hanging seed pod that splits open to drop Sproutlings.</summary>
    public static void DrawEntrance(Canvas c, int x, int y, int openness)
    {
        int shell = Canvas.Hex(0x8A5A2B);
        int shellLight = Canvas.Hex(0xB57C3E);
        int shellDark = Canvas.Hex(0x5A3818);
        int inner = Canvas.Hex(0x1C120A);
        int vine = Canvas.Hex(0x3E7A2A);

        // vine it hangs from
        for (int yy = 0; yy < y - 14; yy++) c.Set(x + ((yy / 4) % 2), yy, vine);
        // pod body: an ellipse 9 wide 10 tall, base 2px above spawn point
        int cy = y - 8;
        for (int dy = -6; dy <= 5; dy++)
            for (int dx = -9; dx <= 9; dx++)
            {
                double e = dx * dx / 81.0 + dy * dy / 36.0;
                if (e > 1) continue;
                int col = e > 0.75 ? shellDark : (dx < -2 && dy < 0 ? shellLight : shell);
                if ((dx + 30) % 5 == 0 && e < 0.8) col = shellDark;
                c.Set(x + dx, cy + dy, col);
            }
        // the split mouth at the bottom
        int open = Math.Clamp(openness, 0, 5);
        for (int dy = 0; dy < open; dy++)
            for (int dx = -(open - dy) - 1; dx <= open - dy + 1; dx++)
                c.Set(x + dx, cy + 5 - dy, inner);
        // tiny leaf on top
        c.Set(x - 1, cy - 7, Leaf);
        c.Set(x - 2, cy - 8, Leaf);
        c.Set(x - 3, cy - 8, LeafDark);
    }

    /// <summary>A round burrow door set in a little mound, with a lantern.</summary>
    public static void DrawExit(Canvas c, int x, int y, int tick, Theme theme)
    {
        int mound = theme switch
        {
            Theme.Frost => Canvas.Hex(0x8FA9C4),
            Theme.Ember => Canvas.Hex(0x6B3A2E),
            Theme.Cavern => Canvas.Hex(0x5B4A7A),
            _ => Canvas.Hex(0x4F8A3A),
        };
        int moundDark = Canvas.Shade(mound, 0.7);
        int door = Canvas.Hex(0x9C5B2E);
        int doorDark = Canvas.Hex(0x6E3B1A);
        int glow = Canvas.Hex(0xFFD86B);

        // mound
        for (int dy = -16; dy <= 0; dy++)
            for (int dx = -15; dx <= 15; dx++)
            {
                double e = dx * dx / 225.0 + (dy * dy) / 256.0;
                if (e <= 1) c.Set(x + dx, y + 1 + dy, e > 0.8 ? moundDark : mound);
            }
        // door (round topped), 11 wide, 12 tall, bottom at y
        for (int dy = 0; dy < 12; dy++)
            for (int dx = -5; dx <= 5; dx++)
            {
                int yy = y - dy;
                if (dy > 6)
                {
                    double r = Math.Sqrt(dx * dx + (dy - 6) * (dy - 6));
                    if (r > 5.4) continue;
                }
                int col = (dx + 6) % 3 == 0 ? doorDark : door;
                c.Set(x + dx, yy, col);
            }
        // warm light spilling from a round window
        c.Set(x, y - 8, glow);
        c.Set(x - 1, y - 8, glow);
        c.Set(x, y - 9, glow);
        c.Set(x - 1, y - 9, glow);
        // knob
        c.Set(x + 3, y - 4, glow);
        // lantern on a post to the right
        int post = Canvas.Hex(0x3A2A1A);
        for (int dy = 0; dy < 16; dy++) c.Set(x + 10, y - dy, post);
        c.Set(x + 11, y - 15, post);
        c.Set(x + 12, y - 15, post);
        int flick = (tick / 5) % 3;
        int lamp = flick == 0 ? glow : Canvas.Hex(0xFFB84A);
        c.FillRect(x + 11, y - 14, 3, 4, lamp);
        for (int dy = -3; dy <= 3; dy++)
            for (int dx = -3; dx <= 3; dx++)
            {
                int d2 = dx * dx + dy * dy;
                if (d2 > 4 && d2 <= 12) c.Blend(x + 12 + dx, y - 12 + dy, glow, 0.25);
            }
    }

    // ---- Job icons (12x12) ----------------------------------------------------------

    private static readonly Dictionary<Skill, string[]> Icons = new()
    {
        [Skill.Glide] = new[]
        {
            "...gggggg...",
            "..gGggggGg..",
            ".gGg....gGg.",
            "gg...dd...gg",
            ".....dd.....",
            ".....bb.....",
            "....bbbb....",
            "....bwkb....",
            "....bbbb....",
            ".....ff.....",
            "............",
            "............",
        },
        [Skill.Cling] = new[]
        {
            "........xx..",
            "....g...xx..",
            "...gG..fxx..",
            "...bb...xx..",
            "..bbwkf.xx..",
            "..bbbb..xx..",
            "..dbbbf.xx..",
            "...dd...xx..",
            "...f....xx..",
            "........xx..",
            "........xx..",
            "........xx..",
        },
        [Skill.Halt] = new[]
        {
            ".....g......",
            "....gGg.....",
            ".....d......",
            "....bbb.....",
            "...bwbwb....",
            "ffbkbkbbff..",
            "...bbbbb....",
            "....ddd.....",
            "....f.f.....",
            "............",
            "rr........rr",
            "............",
        },
        [Skill.Plank] = new[]
        {
            "............",
            "............",
            "..........pp",
            "........pppp",
            "........x...",
            "......pppp..",
            "......x.....",
            "....pppp....",
            "....x.......",
            "..pppp......",
            "..x.........",
            "pppp........",
        },
        [Skill.Burrow] = new[]
        {
            "....xxxx....",
            "....xxxx....",
            "....xxxx....",
            "xxxxyyyyxxxx",
            "xxxxyyyyxxxx",
            "xxxxyyyyxxxx",
            "xxyyyyyyyyxx",
            "xxxyyyyyyxxx",
            "xxxxyyyyxxxx",
            "xxxxxyyxxxxx",
            "xxxxxxxxxxxx",
            "xxxxxxxxxxxx",
        },
        [Skill.Tunnel] = new[]
        {
            "......xxxxxx",
            "......xxxxxx",
            "......y.xxxx",
            "......yy.xxx",
            "yyyyyyyyy.xx",
            "yyyyyyyyyy.x",
            "yyyyyyyyy.xx",
            "......yy.xxx",
            "......y.xxxx",
            "......xxxxxx",
            "......xxxxxx",
            "......xxxxxx",
        },
        [Skill.Slope] = new[]
        {
            "xxxxxxxxxxxx",
            "yy.xxxxxxxxx",
            "yyy.xxxxxxxx",
            ".yyy.xxxxxxx",
            "x.yyy.xxxxxx",
            "xx.yyy.xxxxx",
            "xxx.yyy.yxxx",
            "xxxx.yyyyxxx",
            "xxxxx.yyyxxx",
            "xxxxxyyyyxxx",
            "xxxxxxxxxxxx",
            "xxxxxxxxxxxx",
        },
        [Skill.Wake] = new[]
        {
            "...g........",
            "..gG........",
            "...d........",
            "..bbb...g...",
            ".bbbwk..gg..",
            ".bbbbb.ggggg",
            ".dbbbc.ggggg",
            "..ddd...gg..",
            "..f.f...g...",
            "............",
            "............",
            "............",
        },
        [Skill.Puff] = new[]
        {
            "...w.w......",
            ".w.www.w..w.",
            "..wwswww....",
            ".wwspsww..w.",
            "..wwswww.p..",
            ".w.www.w....",
            "...wGw......",
            "....G.....w.",
            "...gG....p..",
            "....Gg......",
            "....G.......",
            "....G.......",
        },
    };

    public static void DrawIcon(Canvas c, int x, int y, Skill s, bool dim)
    {
        Func<char, int> pal = dim ? ch => Canvas.Shade(Palette(ch), 0.45) : Palette;
        c.Sprite(x, y, Icons[s], pal);
    }

    /// <summary>A big Sproutling drawn at scale, for the title screen.</summary>
    public static void DrawBig(Canvas c, int x, int y, int frame, int scale, bool flip)
    {
        c.Sprite(x, y, Walk[frame % 4], Palette, flip, scale);
    }
}

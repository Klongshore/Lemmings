namespace SproutlingTrek.Core;

/// <summary>The built-in treks. All layouts are original to Sproutling Trek.</summary>
public static class Levels
{
    private const int Bottom = World.PlayHeight - 1;

    private static Dictionary<Skill, int> Jobs(int glide = 0, int cling = 0, int halt = 0, int plank = 0,
        int burrow = 0, int tunnel = 0, int slope = 0) => new()
    {
        [Skill.Glide] = glide,
        [Skill.Cling] = cling,
        [Skill.Halt] = halt,
        [Skill.Plank] = plank,
        [Skill.Burrow] = burrow,
        [Skill.Tunnel] = tunnel,
        [Skill.Slope] = slope,
    };

    /// <summary>A gently wavy ground line.</summary>
    private static int Wave(int x, int baseY, int amp, int seed) =>
        baseY + (int)Math.Round(amp * (0.6 * Math.Sin(x * 0.045 + seed) + 0.4 * Math.Sin(x * 0.13 + seed * 2.3)));

    /// <summary>Makes a flat landing pad whose surface (first solid row) is groundY.</summary>
    private static void Pad(Terrain t, int x, int groundY, int half, Material m = Material.Earth)
    {
        t.FillRect(x - half, groundY - 24, half * 2 + 1, 24, Material.Empty);
        t.FillRect(x - half, groundY, half * 2 + 1, 10, m);
    }

    private static void Earth(Terrain t, int x0, int x1, int baseY, int amp, int seed, int bottom = Bottom) =>
        t.FillColumns(x0, x1, x => Wave(x, baseY, amp, seed), bottom, Material.Earth);

    private static void Rocks(Terrain t, int seed, int count, int minY)
    {
        // little decorative stone lumps buried in earth
        var rng = new Random(seed);
        for (int i = 0; i < count; i++)
        {
            int x = rng.Next(10, t.Width - 10);
            int y = rng.Next(minY, t.Height - 4);
            if (t.Get(x, y) != Material.Earth || t.Get(x, y - 6) != Material.Earth) continue;
            int rx = rng.Next(3, 7), ry = rng.Next(2, 4);
            for (int yy = y - ry; yy <= y + ry; yy++)
                for (int xx = x - rx; xx <= x + rx; xx++)
                {
                    double dx = (xx - x) / (double)rx, dy = (yy - y) / (double)ry;
                    if (dx * dx + dy * dy <= 1 && t.Get(xx, yy) == Material.Earth && t.Get(xx, yy - 3) == Material.Earth)
                        t.Set(xx, yy, Material.Stone);
                }
        }
    }

    public static IReadOnlyList<LevelDef> All { get; } = Build();

    private static List<LevelDef> Build() => new()
    {
        // 1 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Morning Stroll",
            Tip = "No jobs needed. Watch them walk home, then try giving out a few jobs just to see what they do.",
            Theme = Theme.Meadow,
            Count = 10, Needed = 7, Pace = 50, TimeSeconds = 180,
            Entrance = (50, 115), Exit = (420, 159),
            SkillCounts = Jobs(glide: 2, cling: 2, halt: 2, plank: 2, burrow: 2, tunnel: 2, slope: 2),
            Build = t =>
            {
                Earth(t, 0, 479, 158, 3, 1);
                t.FillEllipse(170, 165, 40, 18, Material.Earth);
                t.FillEllipse(300, 166, 30, 12, Material.Earth);
                Pad(t, 50, 158, 12);
                Pad(t, 420, 160, 16);
                Rocks(t, 11, 14, 180);
            },
        },
        // 2 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Straight Down",
            Tip = "Home is under the floor. Pick BURROW and click a Sproutling to dig a way down.",
            Theme = Theme.Meadow,
            Count = 10, Needed = 8, Pace = 50, TimeSeconds = 180,
            Entrance = (60, 70), Exit = (360, 164),
            SkillCounts = Jobs(burrow: 3),
            Build = t =>
            {
                Earth(t, 0, 479, 110, 2, 2, 142);
                Pad(t, 60, 110, 10);
                t.FillRect(0, 165, 480, 55, Material.Earth);
                Earth(t, 0, 479, 166, 2, 5);
                Pad(t, 360, 165, 18);
                t.FillRect(0, 142, 6, 40, Material.Stone);
                t.FillRect(474, 142, 6, 40, Material.Stone);
                Rocks(t, 22, 10, 185);
            },
        },
        // 3 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Mind the Gap",
            Tip = "Give PLANK to the first Sproutling right at the edge. The slow pace gives it time to finish.",
            Theme = Theme.Meadow,
            Count = 10, Needed = 8, Pace = 1, TimeSeconds = 240,
            Entrance = (40, 110), Exit = (420, 149),
            SkillCounts = Jobs(plank: 3),
            Build = t =>
            {
                Earth(t, 0, 229, 150, 2, 3);
                Earth(t, 252, 479, 150, 2, 4);
                Pad(t, 40, 150, 10);
                Pad(t, 222, 150, 7);
                Pad(t, 260, 150, 8);
                Pad(t, 420, 150, 16);
                t.FillRect(230, 0, 22, 220, Material.Empty);
                t.FillRect(230, 196, 22, 24, Material.Water);
                Rocks(t, 33, 12, 170);
            },
        },
        // 4 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Leaf Drop",
            Tip = "The cliff is far too high to fall from. GLIDE lets a Sproutling open its leaf and float down.",
            Theme = Theme.Frost,
            Count = 10, Needed = 9, Pace = 30, TimeSeconds = 200,
            Entrance = (40, 40), Exit = (400, 199),
            SkillCounts = Jobs(glide: 10),
            Build = t =>
            {
                t.FillRect(0, 70, 200, 30, Material.Earth);
                t.FillPolygon(new[] { (0, 100), (200, 100), (180, 140), (60, 150), (0, 150) }, Material.Earth);
                Pad(t, 40, 70, 10);
                Earth(t, 0, 479, 200, 2, 6);
                Pad(t, 400, 200, 16);
                t.FillRect(474, 120, 6, 100, Material.Stone);
            },
        },
        // 5 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Through the Hill",
            Tip = "That hill is too tall to climb. TUNNEL digs straight through it.",
            Theme = Theme.Meadow,
            Count = 15, Needed = 13, Pace = 40, TimeSeconds = 240,
            Entrance = (50, 130), Exit = (420, 169),
            SkillCounts = Jobs(tunnel: 2),
            Build = t =>
            {
                Earth(t, 0, 479, 170, 2, 7);
                t.FillPolygon(new[] { (210, 171), (212, 90), (232, 70), (262, 60), (298, 72), (318, 90), (320, 171) }, Material.Earth);
                Pad(t, 50, 170, 10);
                Pad(t, 420, 170, 16);
                Rocks(t, 55, 10, 185);
            },
        },
        // 6 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Up the Wall",
            Tip = "Stone can't be dug. CLING lets a Sproutling climb straight up and over.",
            Theme = Theme.Cavern,
            Count = 12, Needed = 10, Pace = 40, TimeSeconds = 240,
            Entrance = (50, 140), Exit = (410, 179),
            SkillCounts = Jobs(cling: 12),
            Build = t =>
            {
                Earth(t, 0, 479, 180, 2, 8);
                t.FillRect(228, 130, 24, 51, Material.Stone);
                Pad(t, 50, 180, 10);
                Pad(t, 410, 180, 16);
                t.FillRect(0, 0, 480, 14, Material.Stone);
                Rocks(t, 66, 8, 190);
            },
        },
        // 7 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Wrong Way",
            Tip = "They're heading for the thorns! HALT the first one so the rest turn round.",
            Theme = Theme.Ember,
            Count = 20, Needed = 18, Pace = 50, TimeSeconds = 180,
            Entrance = (230, 120), EntranceDir = -1, Exit = (430, 159),
            SkillCounts = Jobs(halt: 2),
            Build = t =>
            {
                Earth(t, 90, 479, 160, 2, 9);
                Pad(t, 230, 160, 12);
                Pad(t, 430, 160, 16);
                t.FillRect(0, 160, 90, 60, Material.Earth);
                t.FillRect(0, 150, 90, 10, Material.Thorns);
                t.FillRect(90, 150, 4, 10, Material.Empty);
                t.FillRect(0, 200, 480, 20, Material.Earth);
            },
        },
        // 8 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Downhill Dig",
            Tip = "Home is deep inside the hill. SLOPE digs downhill at an angle, all the way down.",
            Theme = Theme.Cavern,
            Count = 15, Needed = 12, Pace = 40, TimeSeconds = 300,
            Entrance = (60, 50), Exit = (440, 205),
            SkillCounts = Jobs(slope: 2, halt: 1),
            Build = t =>
            {
                Earth(t, 0, 479, 82, 2, 10);
                Pad(t, 60, 82, 10);
                // the hidden cave with the door
                for (int y = 100; y < 220; y++)
                    for (int x = 270; x < 480; x++)
                        if (t.Get(x, y) == Material.Stone) t.Set(x, y, Material.Earth);
                t.FillRect(262, 160, 218, 46, Material.Empty);
                t.FillEllipse(380, 172, 118, 22, Material.Empty);
                t.FillRect(240, 206, 240, 14, Material.Earth);
                Pad(t, 440, 206, 14);
            },
        },
        // 9 ----------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Two Dangers",
            Tip = "Thorns to the left, water to the right. HALT the first, then lay a bridge.",
            Theme = Theme.Ember,
            Count = 15, Needed = 13, Pace = 1, TimeSeconds = 300,
            Entrance = (200, 80), EntranceDir = -1, Exit = (450, 119),
            SkillCounts = Jobs(halt: 1, plank: 2),
            Build = t =>
            {
                Earth(t, 110, 352, 120, 1, 11, 170);
                Pad(t, 200, 120, 10);
                Pad(t, 346, 120, 6);
                t.FillRect(0, 170, 480, 50, Material.Earth);
                t.FillRect(0, 160, 110, 10, Material.Thorns);
                t.FillRect(353, 160, 24, 10, Material.Water);
                Earth(t, 377, 479, 120, 1, 12, 170);
                Pad(t, 384, 120, 7);
                Pad(t, 450, 120, 14);
            },
        },
        // 10 ---------------------------------------------------------------------------
        new LevelDef
        {
            Name = "The Long Way Home",
            Tip = "A bridge, a hill and a floor stand between them and home. You know every job you need now.",
            Theme = Theme.Frost,
            Count = 20, Needed = 15, Pace = 1, TimeSeconds = 420,
            Entrance = (40, 110), Exit = (420, 203),
            SkillCounts = Jobs(glide: 2, cling: 2, halt: 2, plank: 3, burrow: 2, tunnel: 2, slope: 1),
            Build = t =>
            {
                // start ledge, then a gap
                Earth(t, 0, 139, 150, 2, 13, 175);
                Pad(t, 40, 150, 10);
                Pad(t, 133, 150, 6);
                t.FillRect(140, 190, 24, 30, Material.Water);
                // middle ground with a hill in the way
                Earth(t, 164, 479, 150, 2, 14, 175);
                Pad(t, 170, 150, 6);
                t.FillPolygon(new[] { (236, 151), (238, 100), (252, 90), (272, 86), (290, 98), (294, 151) }, Material.Earth);
                // floor over the home chamber
                t.FillRect(0, 176, 140, 44, Material.Earth);
                t.FillRect(164, 176, 316, 44, Material.Earth);
                t.FillRect(340, 176, 140, 28, Material.Empty);
                Pad(t, 420, 204, 14);
                t.FillRect(334, 176, 6, 30, Material.Stone);
                t.FillRect(474, 176, 6, 30, Material.Stone);
                Rocks(t, 1010, 10, 160);
            },
        },
        // The next three can only be won with a halter who is woken again: everyone has to come home.
        // 11 ---------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Wait For Me",
            Tip = "They come too fast for one bridge builder. HALT the second to hold the rest back. When the bridge is done, WAKE (8) it. All of them must get home.",
            Theme = Theme.Meadow,
            Count = 10, Needed = 10, Pace = 82, TimeSeconds = 240,
            Entrance = (50, 110), Exit = (420, 149),
            SkillCounts = Jobs(halt: 1, plank: 1),
            Build = t =>
            {
                Earth(t, 0, 259, 150, 2, 21);
                Earth(t, 282, 479, 150, 2, 22);
                Pad(t, 50, 150, 10);
                Pad(t, 250, 150, 9);
                Pad(t, 292, 150, 10);
                Pad(t, 420, 150, 16);
                t.FillRect(260, 0, 22, 220, Material.Empty);
                t.FillRect(260, 192, 22, 28, Material.Water);
                Rocks(t, 111, 12, 172);
            },
        },
        // 12 ---------------------------------------------------------------------------
        new LevelDef
        {
            Name = "Soft Landing",
            Tip = "One leaf, one long drop. Hold the others at the top while the first floats down and lays a ramp for them to land on.",
            Theme = Theme.Ember,
            Count = 10, Needed = 10, Pace = 60, TimeSeconds = 300,
            Entrance = (300, 60), EntranceDir = 1, Exit = (60, 159),
            SkillCounts = Jobs(glide: 1, halt: 1, plank: 2),
            Build = t =>
            {
                // the high shelf they start on, with a cave underneath that leads home
                Earth(t, 200, 389, 92, 0, 23, 122);
                Earth(t, 0, 199, 92, 0, 23, 126);
                t.FillRect(0, 60, 200, 40, Material.Empty);
                t.FillPolygon(new[] { (0, 100), (0, 40), (120, 52), (196, 70), (214, 92), (214, 126), (0, 126) }, Material.Earth);
                // the lower floor
                Earth(t, 0, 479, 160, 1, 24);
                Pad(t, 60, 160, 16);
                t.FillRect(380, 122, 86, 38, Material.Empty);
                t.FillRect(380, 160, 86, 10, Material.Earth);
                t.FillRect(466, 60, 14, 160, Material.Stone);
                Rocks(t, 112, 12, 176);
            },
        },
        // 13 ---------------------------------------------------------------------------
        new LevelDef
        {
            Name = "One at a Time",
            Tip = "A tunnel, then a wide stretch of water. If the hill opens too soon they will all run through. Keep them waiting.",
            Theme = Theme.Cavern,
            Count = 12, Needed = 12, Pace = 75, TimeSeconds = 300,
            Entrance = (74, 130), Exit = (440, 151),
            SkillCounts = Jobs(halt: 2, plank: 3, tunnel: 1),
            Build = t =>
            {
                // The waiting room between wall and hill is kept short on purpose: nobody can be
                // walked up and down it for long enough to do without a halter.
                Earth(t, 0, 229, 170, 1, 25);
                t.FillPolygon(new[] { (94, 172), (96, 108), (106, 92), (116, 86), (127, 94), (136, 112), (138, 172) }, Material.Earth);
                t.FillRect(0, 50, 60, 170, Material.Stone);
                Pad(t, 74, 170, 10);
                Pad(t, 218, 170, 11);
                t.FillRect(230, 0, 40, 220, Material.Empty);
                t.FillRect(230, 198, 40, 22, Material.Water);
                Earth(t, 270, 479, 152, 1, 26);
                Pad(t, 278, 152, 8);
                Pad(t, 440, 152, 16);
                Rocks(t, 113, 10, 186);
            },
        },
    };
}

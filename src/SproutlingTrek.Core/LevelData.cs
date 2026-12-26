namespace SproutlingTrek.Core;

/// <summary>A level as the editor sees it: everything can be changed, and it may still be unfinished.</summary>
public sealed class LevelData
{
    public const int MaxName = 24, MaxTip = 180;
    public const int MinCount = 1, MaxCount = 100;
    public const int MinPace = 1, MaxPace = 99;
    public const int MinTime = 10, MaxTime = 1800;
    public const int MaxJobs = 99;

    public string Name { get; set; } = "";
    public string Tip { get; set; } = "";
    public Theme Theme { get; set; } = Theme.Meadow;
    public int Count { get; set; } = 10;
    public int Needed { get; set; } = 7;
    public int Pace { get; set; } = 50;
    public int TimeSeconds { get; set; } = 240;
    /// <summary>Where the Sproutlings appear, or null if there is no seed pod yet.</summary>
    public (int X, int Y)? Entrance { get; set; }
    public int EntranceDir { get; set; } = 1;
    /// <summary>Feet position at the home door, or null if there is no door yet.</summary>
    public (int X, int Y)? Exit { get; set; }
    /// <summary>How many of each limited job there are, in the order of <see cref="Skills.All"/>.</summary>
    public int[] Jobs { get; private init; } = new int[Skills.All.Length];
    public Terrain Map { get; } = new(World.PlayWidth, World.PlayHeight);

    /// <summary>A new level: flat ground, a seed pod, a door and two of every job. It can be played as it is.</summary>
    public static LevelData Blank()
    {
        var d = new LevelData { Name = "My Level", Entrance = (60, 120), Exit = (420, 159) };
        Array.Fill(d.Jobs, 2);
        d.Map.FillRect(0, 160, World.PlayWidth, World.PlayHeight - 160, Material.Earth);
        return d;
    }

    public static LevelData From(LevelDef def)
    {
        var d = new LevelData
        {
            Name = def.Name,
            Tip = def.Tip,
            Theme = def.Theme,
            Count = def.Count,
            Needed = def.Needed,
            Pace = def.Pace,
            TimeSeconds = def.TimeSeconds,
            Entrance = def.Entrance,
            EntranceDir = def.EntranceDir,
            Exit = def.Exit,
        };
        foreach (var kv in def.SkillCounts) d.Jobs[(int)kv.Key] = kv.Value;
        d.Map.Restore(def.CreateTerrain().Snapshot());
        return d;
    }

    public LevelData Clone()
    {
        var d = new LevelData
        {
            Name = Name,
            Tip = Tip,
            Theme = Theme,
            Count = Count,
            Needed = Needed,
            Pace = Pace,
            TimeSeconds = TimeSeconds,
            Entrance = Entrance,
            EntranceDir = EntranceDir,
            Exit = Exit,
            Jobs = (int[])Jobs.Clone(),
        };
        d.Map.Restore(Map.Snapshot());
        return d;
    }

    /// <summary>
    /// The first thing that keeps this level from being played, in plain words, or null if it is ready.
    /// It can't tell whether the level can be won: that takes a test play.
    /// </summary>
    public string? Problem()
    {
        if (string.IsNullOrWhiteSpace(Name)) return "THE LEVEL HAS NO NAME.";
        if (Entrance is not { } pod) return "THERE IS NO SEED POD TO START FROM.";
        if (Exit is not { } door) return "THERE IS NO HOME DOOR.";
        if (Needed > Count) return $"IT NEEDS {Needed} HOME, BUT ONLY {Count} COME OUT.";
        if (Map.IsSolid(pod.X, pod.Y)) return "THE SEED POD IS BURIED IN THE GROUND.";
        int ground = Map.FirstSolidBelow(pod.X, pod.Y);
        bool safe = ground < Map.Height;
        for (int y = pod.Y; y < ground && safe; y++) safe = !Map.IsDeadly(pod.X, y);
        if (!safe) return "THERE IS NO SAFE GROUND UNDER THE SEED POD.";
        if (ground - 1 - pod.Y > World.SplatDistance && Jobs[(int)Skill.Glide] == 0)
            return "THE DROP FROM THE SEED POD IS TOO HIGH WITHOUT GLIDE JOBS.";
        if (Map.IsSolid(door.X, door.Y)) return "THE HOME DOOR IS BURIED IN THE GROUND.";
        if (Map.IsDeadly(door.X, door.Y)) return "THE HOME DOOR IS IN WATER OR THORNS.";
        if (!Map.IsSolid(door.X, door.Y + 1)) return "THE HOME DOOR HAS NO GROUND UNDER IT.";
        return null;
    }

    /// <summary>The playable level. Only for a level without a <see cref="Problem"/>.</summary>
    public LevelDef ToLevelDef()
    {
        if (Problem() is { } problem) throw new InvalidOperationException(problem);
        var cells = Map.Snapshot();
        return new LevelDef
        {
            Name = Name,
            Tip = Tip,
            Theme = Theme,
            Count = Count,
            Needed = Needed,
            Pace = Pace,
            TimeSeconds = TimeSeconds,
            Entrance = Entrance!.Value,
            EntranceDir = EntranceDir,
            Exit = Exit!.Value,
            SkillCounts = Skills.All.ToDictionary(s => s, s => Jobs[(int)s]),
            Build = t => t.Restore(cells),
        };
    }
}

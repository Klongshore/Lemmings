namespace SproutlingTrek.Core;

public enum Theme
{
    Meadow,
    Cavern,
    Frost,
    Ember,
}

/// <summary>Everything needed to start a level.</summary>
public sealed class LevelDef
{
    public required string Name { get; init; }
    public required string Tip { get; init; }
    public Theme Theme { get; init; } = Theme.Meadow;
    public required int Count { get; init; }
    public required int Needed { get; init; }
    /// <summary>Starting release pace, 1 (slow) to 99 (fast). The player can't go below it.</summary>
    public int Pace { get; init; } = 50;
    public int TimeSeconds { get; init; } = 300;
    public required (int X, int Y) Entrance { get; init; }
    public int EntranceDir { get; init; } = 1;
    /// <summary>Feet position at the exit door. Ground is expected at Y+1.</summary>
    public required (int X, int Y) Exit { get; init; }
    public required IReadOnlyDictionary<Skill, int> SkillCounts { get; init; }
    public required Action<Terrain> Build { get; init; }

    public Terrain CreateTerrain()
    {
        var t = new Terrain(World.PlayWidth, World.PlayHeight);
        Build(t);
        return t;
    }

    public int NeededPercent => (int)Math.Ceiling(Needed * 100.0 / Count);
}

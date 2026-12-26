namespace SproutlingTrek.Core;

/// <summary>The jobs a player can hand out to Sproutlings.</summary>
public enum Skill
{
    Glide = 0,
    Cling = 1,
    Halt = 2,
    Plank = 3,
    Burrow = 4,
    Tunnel = 5,
    Slope = 6,
    /// <summary>Sends a halting Sproutling on its way again. Free to use.</summary>
    Wake = 7,
    /// <summary>The Sproutling goes to seed and bursts. Free to use.</summary>
    Puff = 8,
}

public static class Skills
{
    /// <summary>The jobs a trek hands out in limited numbers.</summary>
    public static readonly Skill[] All =
        { Skill.Glide, Skill.Cling, Skill.Halt, Skill.Plank, Skill.Burrow, Skill.Tunnel, Skill.Slope };

    /// <summary>The two that are always there and never run out.</summary>
    public static readonly Skill[] Free = { Skill.Wake, Skill.Puff };

    /// <summary>Everything on the bottom bar, in key order (1 to 9).</summary>
    public static readonly Skill[] OnBar = All.Concat(Free).ToArray();

    public static bool IsFree(Skill s) => s is Skill.Wake or Skill.Puff;

    public static string Name(Skill s) => s switch
    {
        Skill.Glide => "GLIDE",
        Skill.Cling => "CLING",
        Skill.Halt => "HALT",
        Skill.Plank => "PLANK",
        Skill.Burrow => "BURROW",
        Skill.Tunnel => "TUNNEL",
        Skill.Slope => "SLOPE",
        Skill.Wake => "WAKE",
        Skill.Puff => "PUFF",
        _ => s.ToString().ToUpperInvariant(),
    };

    public static string Hint(Skill s) => s switch
    {
        Skill.Glide => "OPENS ITS LEAF TO FLOAT DOWN SAFELY",
        Skill.Cling => "CLIMBS STRAIGHT UP WALLS",
        Skill.Halt => "STANDS STILL AND TURNS OTHERS AROUND",
        Skill.Plank => "LAYS A RAMP OF 12 PLANKS",
        Skill.Burrow => "DIGS STRAIGHT DOWN",
        Skill.Tunnel => "DIGS SIDEWAYS THROUGH A WALL",
        Skill.Slope => "DIGS DOWNHILL AT AN ANGLE",
        Skill.Wake => "SENDS A HALTER ON ITS WAY AGAIN (FREE)",
        Skill.Puff => "A STUCK ONE BURSTS INTO SEEDS (FREE)",
        _ => "",
    };
}

public enum WalkerState
{
    Falling,
    Walking,
    Climbing,
    ClimbingOver,
    Halting,
    Planking,
    Shrugging,
    Burrowing,
    Tunneling,
    Sloping,
    Splatting,
    Drowning,
    Seeding,
    Exiting,
    Saved,
    Lost,
}

/// <summary>One Sproutling. X is the centre column, Y is the row its feet occupy (ground is at Y+1).</summary>
public sealed class Walker
{
    public Walker(int id, int x, int y, int dir)
    {
        Id = id;
        X = x;
        Y = y;
        Dir = dir;
        State = WalkerState.Falling;
    }

    public int Id { get; }
    public int X { get; internal set; }
    public int Y { get; internal set; }
    /// <summary>+1 facing right, -1 facing left.</summary>
    public int Dir { get; internal set; }
    public WalkerState State { get; internal set; }
    public bool CanGlide { get; internal set; }
    public bool CanCling { get; internal set; }
    public int FallDistance { get; internal set; }
    public int StateTicks { get; internal set; }
    public int PlanksLeft { get; internal set; }
    /// <summary>Counts every tick of life, used for animation.</summary>
    public int Age { get; internal set; }

    public bool IsGlidingOpen => State == WalkerState.Falling && CanGlide && FallDistance > World.GlideOpenDistance;

    public bool IsActive => State is not (WalkerState.Saved or WalkerState.Lost);

    public bool IsDying => State is WalkerState.Splatting or WalkerState.Drowning or WalkerState.Seeding;

    /// <summary>Still in play and moving (halters stay put until they are woken, so they don't count).</summary>
    public bool IsStillTrekking => IsActive && State != WalkerState.Halting;

    internal void SetState(WalkerState s)
    {
        State = s;
        StateTicks = 0;
    }

    public string Label => State switch
    {
        WalkerState.Falling => IsGlidingOpen ? "GLIDER" : "FALLER",
        WalkerState.Climbing or WalkerState.ClimbingOver => "CLINGER",
        WalkerState.Halting => "HALTER",
        WalkerState.Planking => "PLANKER",
        WalkerState.Shrugging => "PLANKER",
        WalkerState.Burrowing => "BURROWER",
        WalkerState.Tunneling => "TUNNELER",
        WalkerState.Sloping => "SLOPER",
        WalkerState.Seeding => "PUFFING UP",
        _ => "WALKER",
    };
}

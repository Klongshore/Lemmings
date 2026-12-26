using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

internal static class TestLevels
{
    public static Dictionary<Skill, int> AllJobs(int n = 10) => Skills.All.ToDictionary(s => s, _ => n);

    /// <summary>A small test level: flat ground at row 150, one Sproutling dropped close to the ground.</summary>
    public static LevelDef Make(Action<Terrain>? extra = null, int count = 1, int needed = 1, (int, int)? entrance = null,
        (int, int)? exit = null, int dir = 1, int timeSeconds = 120, Dictionary<Skill, int>? jobs = null, int pace = 99) => new()
    {
        Name = "Test",
        Tip = "",
        Count = count,
        Needed = needed,
        Pace = pace,
        TimeSeconds = timeSeconds,
        Entrance = entrance ?? (100, 145),
        EntranceDir = dir,
        Exit = exit ?? (470, 0),
        SkillCounts = jobs ?? AllJobs(),
        Build = t =>
        {
            t.FillRect(0, 150, 480, 70, Material.Earth);
            extra?.Invoke(t);
        },
    };

    /// <summary>Steps until the first Sproutling has landed and is walking.</summary>
    public static Walker FirstWalking(World w, int maxTicks = 200)
    {
        for (int i = 0; i < maxTicks; i++)
        {
            w.Step();
            var first = w.Walkers.FirstOrDefault();
            if (first is { State: WalkerState.Walking }) return first;
        }
        Assert.Fail("No Sproutling started walking.");
        return null!;
    }

    public static void Run(World w, int ticks)
    {
        for (int i = 0; i < ticks && !w.IsOver; i++) w.Step();
    }

    public static void RunUntil(World w, Func<bool> done, int maxTicks = 5000)
    {
        for (int i = 0; i < maxTicks && !w.IsOver && !done(); i++) w.Step();
    }
}

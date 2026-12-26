using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>
/// Plays every built-in trek with a simple scripted strategy to prove it can be won,
/// and checks that the harder treks can't be won by doing nothing.
/// </summary>
[TestClass]
public class LevelSolutionTests
{
    /// <summary>A rule: when a Sproutling matches, give it a job (up to a number of times).</summary>
    private sealed record Rule(Skill Skill, Func<Walker, bool> When, int Times = 1);

    private static World Play(int levelIndex, params Rule[] rules)
    {
        var world = new World(Levels.All[levelIndex]);
        var used = new int[rules.Length];
        while (!world.IsOver)
        {
            world.Step();
            for (int r = 0; r < rules.Length; r++)
            {
                if (used[r] >= rules[r].Times) continue;
                foreach (var w in world.Walkers)
                {
                    if (!world.CanAssign(w, rules[r].Skill) || !rules[r].When(w)) continue;
                    world.TryAssign(w, rules[r].Skill);
                    used[r]++;
                    break;
                }
            }
        }
        return world;
    }

    private static void AssertWon(World w) =>
        Assert.IsTrue(w.Won, $"{w.Level.Name}: saved {w.SavedCount}, needed {w.Level.Needed}, lost {w.LostCount}");

    private static bool Walking(Walker w) => w.State == WalkerState.Walking;

    [TestMethod]
    public void MorningStroll_NoJobsGiven_IsWon() => AssertWon(Play(0));

    [TestMethod]
    public void StraightDown_OneBurrowInTheMiddle_IsWon() =>
        AssertWon(Play(1, new Rule(Skill.Burrow, w => Walking(w) && w.X >= 200)));

    [TestMethod]
    public void MindTheGap_PlankAtTheEdge_IsWon() =>
        AssertWon(Play(2, new Rule(Skill.Plank, w => Walking(w) && w.Dir > 0 && w.X >= 226)));

    [TestMethod]
    public void LeafDrop_GlideForEveryone_IsWon() =>
        AssertWon(Play(3, new Rule(Skill.Glide, w => w.State is WalkerState.Walking or WalkerState.Falling, 10)));

    [TestMethod]
    public void ThroughTheHill_TunnelAtTheFoot_IsWon() =>
        AssertWon(Play(4, new Rule(Skill.Tunnel, w => Walking(w) && w.Dir > 0 && w.X >= 205)));

    [TestMethod]
    public void UpTheWall_ClingForEveryone_IsWon() =>
        AssertWon(Play(5, new Rule(Skill.Cling, w => Walking(w), 12)));

    [TestMethod]
    public void WrongWay_HaltTheFirst_IsWon() =>
        AssertWon(Play(6, new Rule(Skill.Halt, w => Walking(w) && w.X <= 200)));

    [TestMethod]
    public void DownhillDig_OneSlopeFromThePlateau_IsWon() =>
        AssertWon(Play(7, new Rule(Skill.Slope, w => Walking(w) && w.Dir > 0 && w.X >= 160)));

    [DataTestMethod]
    [DataRow(80)]
    [DataRow(240)]
    [DataRow(280)]
    public void DownhillDig_SlopeStartedAlmostAnywhere_IsStillWon(int startX) =>
        AssertWon(Play(7, new Rule(Skill.Slope, w => Walking(w) && w.Dir > 0 && w.X >= startX)));

    [TestMethod]
    public void TwoDangers_HaltThenBridge_IsWon() =>
        AssertWon(Play(8,
            new Rule(Skill.Halt, w => Walking(w) && w.X <= 180),
            new Rule(Skill.Plank, w => Walking(w) && w.Dir > 0 && w.X >= 349)));

    [TestMethod]
    public void LongWayHome_BridgeTunnelBurrow_IsWon() =>
        AssertWon(Play(9,
            new Rule(Skill.Plank, w => Walking(w) && w.Dir > 0 && w.X >= 136 && w.X < 140),
            new Rule(Skill.Tunnel, w => Walking(w) && w.Dir > 0 && w.X >= 228 && w.X < 236),
            new Rule(Skill.Burrow, w => Walking(w) && w.X >= 395 && w.X <= 410)));

    [TestMethod]
    public void EveryTrekAfterTheFirst_NoJobsGiven_IsLost()
    {
        for (int i = 1; i < Levels.All.Count; i++)
        {
            var w = Play(i);
            Assert.IsFalse(w.Won, $"{w.Level.Name} can be won without any jobs");
        }
    }

    [TestMethod]
    public void EveryTrek_Built_HasGroundUnderTheDoorAndAReachableEntrance()
    {
        foreach (var lvl in Levels.All)
        {
            var t = lvl.CreateTerrain();
            Assert.IsTrue(t.IsSolid(lvl.Exit.X, lvl.Exit.Y + 1), $"{lvl.Name}: no ground under the door");
            Assert.IsFalse(t.IsSolid(lvl.Exit.X, lvl.Exit.Y), $"{lvl.Name}: door is buried");
            int ground = t.FirstSolidBelow(lvl.Entrance.X, lvl.Entrance.Y);
            Assert.IsTrue(ground - lvl.Entrance.Y <= World.SplatDistance, $"{lvl.Name}: entrance drop is deadly");
            Assert.IsTrue(lvl.Needed <= lvl.Count);
        }
    }
}

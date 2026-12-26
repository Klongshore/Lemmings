using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>What keeps a level from being played, in plain words.</summary>
[TestClass]
public class LevelProblemTests
{
    private static void Says(string words, Action<LevelData> spoil)
    {
        var level = LevelData.Blank();
        spoil(level);
        StringAssert.Contains(level.Problem() ?? "(no problem)", words);
        Assert.ThrowsException<InvalidOperationException>(() => level.ToLevelDef());
    }

    [TestMethod]
    public void BlankLevel_Checked_IsReadyAndCanBeWonAsItIs()
    {
        var level = LevelData.Blank();
        Assert.IsNull(level.Problem());
        var world = new World(level.ToLevelDef());
        while (!world.IsOver) world.Step();
        Assert.AreEqual(level.Count, world.SavedCount);
    }

    [TestMethod]
    public void EveryBuiltInTrek_Checked_HasNoProblem()
    {
        foreach (var trek in Levels.All) Assert.IsNull(LevelData.From(trek).Problem(), trek.Name);
    }

    [TestMethod] public void NoName_Checked_IsAProblem() => Says("NO NAME", l => l.Name = " ");
    [TestMethod] public void NoPod_Checked_IsAProblem() => Says("NO SEED POD", l => l.Entrance = null);
    [TestMethod] public void NoDoor_Checked_IsAProblem() => Says("NO HOME DOOR", l => l.Exit = null);
    [TestMethod] public void MoreNeededThanComeOut_Checked_IsAProblem() => Says("NEEDS 11 HOME, BUT ONLY 10", l => l.Needed = 11);
    [TestMethod] public void PodInTheGround_Checked_IsAProblem() => Says("POD IS BURIED", l => l.Entrance = (60, 180));
    [TestMethod] public void DoorInTheGround_Checked_IsAProblem() => Says("DOOR IS BURIED", l => l.Exit = (420, 180));
    [TestMethod] public void DoorInTheAir_Checked_IsAProblem() => Says("NO GROUND UNDER IT", l => l.Exit = (420, 100));
    [TestMethod] public void DoorInWater_Checked_IsAProblem() => Says("IN WATER OR THORNS", l => l.Map.FillRect(400, 150, 40, 10, Material.Water));
    [TestMethod] public void WaterUnderThePod_Checked_IsAProblem() => Says("NO SAFE GROUND", l => l.Map.FillRect(40, 155, 40, 5, Material.Water));
    [TestMethod] public void NothingUnderThePod_Checked_IsAProblem() => Says("NO SAFE GROUND", l => l.Map.FillRect(40, 0, 40, 220, Material.Empty));

    [TestMethod]
    public void HighDropWithoutGlide_Checked_IsAProblemUntilAGlideJobIsAdded()
    {
        var level = LevelData.Blank();
        level.Entrance = (60, 40);
        level.Jobs[(int)Skill.Glide] = 0;
        StringAssert.Contains(level.Problem(), "TOO HIGH WITHOUT GLIDE");
        level.Jobs[(int)Skill.Glide] = 1;
        Assert.IsNull(level.Problem());
    }

    [DataTestMethod]
    [DataRow(0, true)]
    [DataRow(1, false)]
    public void DropAtTheLimit_CheckedAndPlayed_BothAgree(int extra, bool safe)
    {
        var level = LevelData.Blank();
        Array.Clear(level.Jobs);
        level.Entrance = (60, 159 - World.SplatDistance - extra);
        // the game falls three pixels at a time, but counts each of them
        Assert.AreEqual(safe, level.Problem() is null);
        level.Jobs[(int)Skill.Glide] = 1;
        var world = new World(level.ToLevelDef());
        while (!world.IsOver) world.Step();
        Assert.AreEqual(safe, world.Won);
    }
}

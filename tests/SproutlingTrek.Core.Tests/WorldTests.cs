using Moq;
using SproutlingTrek.Core;
using static SproutlingTrek.Core.Tests.TestLevels;

namespace SproutlingTrek.Core.Tests;

[TestClass]
public class WorldTests
{
    [TestMethod]
    public void FreshLevel_BeforeEntranceOpens_ReleasesNobody()
    {
        var w = new World(Make());
        for (int i = 0; i < World.EntranceOpenTicks - 1; i++) w.Step();
        Assert.AreEqual(0, w.Released);
    }

    [TestMethod]
    public void EntranceOpen_ReleaseHappens_EventIsRaised()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(), events.Object);
        Run(w, World.EntranceOpenTicks + 1);
        events.Verify(e => e.Released(It.IsAny<Walker>()), Times.Once);
    }

    [TestMethod]
    public void SproutlingOnFlatGround_TicksPass_WalksOnePixelPerTickInItsDirection()
    {
        var w = new World(Make());
        var s = FirstWalking(w);
        int x = s.X;
        Run(w, 10);
        Assert.AreEqual(x + 10, s.X);
        Assert.AreEqual(149, s.Y);
    }

    [TestMethod]
    public void TallWallAhead_SproutlingReachesIt_TurnsAround()
    {
        var w = new World(Make(t => t.FillRect(120, 100, 10, 50, Material.Stone)));
        var s = FirstWalking(w);
        RunUntil(w, () => s.Dir < 0, 200);
        Assert.AreEqual(-1, s.Dir);
        Assert.IsTrue(s.X < 120);
    }

    [TestMethod]
    public void SmallStepAhead_SproutlingReachesIt_StepsUpOntoIt()
    {
        var w = new World(Make(t => t.FillRect(110, 146, 40, 4, Material.Earth)));
        var s = FirstWalking(w);
        RunUntil(w, () => s.X > 115, 200);
        Assert.AreEqual(145, s.Y);
        Assert.AreEqual(1, s.Dir);
    }

    [TestMethod]
    public void HighDrop_SproutlingFallsTooFar_IsLostWithSplat()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(entrance: (100, 20)), events.Object);
        Run(w, 400);
        Assert.AreEqual(1, w.LostCount);
        events.Verify(e => e.Lost(It.IsAny<Walker>(), LossKind.Splat), Times.Once);
    }

    [TestMethod]
    public void HighDropWithGlide_SproutlingFalls_LandsSafely()
    {
        var w = new World(Make(entrance: (100, 20)));
        Run(w, World.EntranceOpenTicks);
        var s = w.Walkers[0];
        Assert.IsTrue(w.TryAssign(s, Skill.Glide));
        RunUntil(w, () => s.State == WalkerState.Walking, 400);
        Assert.AreEqual(WalkerState.Walking, s.State);
        Assert.AreEqual(0, w.LostCount);
    }

    [TestMethod]
    public void GlideAlreadyGiven_GivenAgain_IsRefusedAndNotSpent()
    {
        var w = new World(Make(entrance: (100, 20)));
        Run(w, World.EntranceOpenTicks);
        var s = w.Walkers[0];
        w.TryAssign(s, Skill.Glide);
        int left = w.SkillsLeft(Skill.Glide);
        Assert.IsFalse(w.TryAssign(s, Skill.Glide));
        Assert.AreEqual(left, w.SkillsLeft(Skill.Glide));
    }

    [TestMethod]
    public void FallingSproutling_GivenBurrow_IsRefused()
    {
        var w = new World(Make(entrance: (100, 20)));
        Run(w, World.EntranceOpenTicks);
        Assert.IsFalse(w.TryAssign(w.Walkers[0], Skill.Burrow));
    }

    [TestMethod]
    public void WaterAhead_SproutlingWalksIn_Drowns()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(t => t.FillRect(130, 150, 30, 70, Material.Water)), events.Object);
        Run(w, 300);
        Assert.AreEqual(1, w.LostCount);
        events.Verify(e => e.Lost(It.IsAny<Walker>(), LossKind.Drowned), Times.Once);
    }

    [TestMethod]
    public void HalterInPlace_AnotherSproutlingWalksUp_TurnsBack()
    {
        var w = new World(Make(count: 2, pace: 99));
        var first = FirstWalking(w);
        Run(w, 30);
        Assert.IsTrue(w.TryAssign(first, Skill.Halt));
        var second = w.Walkers[1];
        RunUntil(w, () => second.Dir < 0, 300);
        Assert.AreEqual(-1, second.Dir);
        Assert.IsTrue(second.X < first.X);
    }

    [TestMethod]
    public void Burrower_OnEarth_DigsStraightDown()
    {
        var w = new World(Make());
        var s = FirstWalking(w);
        int x = s.X;
        w.TryAssign(s, Skill.Burrow);
        Run(w, World.BurrowEveryTicks * 10);
        Assert.AreEqual(x, s.X);
        Assert.IsTrue(s.Y >= 158);
        Assert.AreEqual(Material.Empty, w.Terrain.Get(x, 152));
    }

    [TestMethod]
    public void Burrower_ReachesStone_StopsAndWalks()
    {
        var w = new World(Make(t => t.FillRect(0, 155, 480, 5, Material.Stone)));
        var s = FirstWalking(w);
        w.TryAssign(s, Skill.Burrow);
        RunUntil(w, () => s.State == WalkerState.Walking, 200);
        Assert.AreEqual(WalkerState.Walking, s.State);
        Assert.AreEqual(Material.Stone, w.Terrain.Get(s.X, 155));
    }

    [TestMethod]
    public void Planker_OnFlatGround_LaysARisingRamp()
    {
        var w = new World(Make());
        var s = FirstWalking(w);
        int startY = s.Y;
        w.TryAssign(s, Skill.Plank);
        RunUntil(w, () => s.State != WalkerState.Planking, 400);
        Assert.AreEqual(startY - World.PlanksPerJob, s.Y);
        Assert.AreEqual(Material.Plank, w.Terrain.Get(s.X, s.Y + 1));
    }

    [TestMethod]
    public void Planker_RunningLow_EventIsRaisedOnce()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(), events.Object);
        var s = FirstWalking(w);
        w.TryAssign(s, Skill.Plank);
        Run(w, 200);
        events.Verify(e => e.PlanksRunningLow(s), Times.Once);
    }

    [TestMethod]
    public void Tunneler_FacingEarthWall_DigsThroughAndWalksOn()
    {
        var w = new World(Make(t => t.FillRect(130, 90, 30, 60, Material.Earth)));
        var s = FirstWalking(w);
        RunUntil(w, () => s.X >= 125, 100);
        w.TryAssign(s, Skill.Tunnel);
        RunUntil(w, () => s.X > 165, 400);
        Assert.IsTrue(s.X > 165);
        Assert.AreEqual(149, s.Y);
        Assert.AreEqual(Material.Empty, w.Terrain.Get(145, 145));
    }

    [TestMethod]
    public void Tunneler_FacingStone_TurnsAround()
    {
        var w = new World(Make(t => t.FillRect(130, 90, 30, 60, Material.Stone)));
        var s = FirstWalking(w);
        RunUntil(w, () => s.X >= 124, 100);
        w.TryAssign(s, Skill.Tunnel);
        RunUntil(w, () => s.State == WalkerState.Walking, 100);
        Assert.AreEqual(-1, s.Dir);
    }

    [TestMethod]
    public void Sloper_OnThickEarth_DigsDownhillAtAnAngle()
    {
        var w = new World(Make());
        var s = FirstWalking(w);
        int x = s.X, y = s.Y;
        w.TryAssign(s, Skill.Slope);
        Run(w, World.SlopeEveryTicks * 10 + 1);
        Assert.AreEqual(WalkerState.Sloping, s.State);
        Assert.IsTrue(s.X - x >= 16);
        Assert.IsTrue(s.Y - y >= 8);
    }

    [TestMethod]
    public void Clinger_ReachesTallWall_ClimbsOverTheTop()
    {
        var w = new World(Make(t => t.FillRect(130, 110, 10, 40, Material.Stone)));
        var s = FirstWalking(w);
        w.TryAssign(s, Skill.Cling);
        RunUntil(w, () => s.X > 140, 400);
        Assert.IsTrue(s.X > 140);
        Assert.AreEqual(0, w.LostCount);
    }

    [TestMethod]
    public void SproutlingReachesDoor_AfterExitAnimation_CountsAsSavedAndRaisesEvent()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(exit: (150, 149)), events.Object);
        Run(w, 300);
        Assert.AreEqual(1, w.SavedCount);
        Assert.IsTrue(w.IsOver);
        Assert.IsTrue(w.Won);
        events.Verify(e => e.Saved(It.IsAny<Walker>()), Times.Once);
    }

    [TestMethod]
    public void ClockRunsOut_SproutlingsStillWalking_LevelEndsAndTheyAreLost()
    {
        var w = new World(Make(timeSeconds: 3));
        Run(w, 3 * World.TicksPerSecond + 5);
        Assert.IsTrue(w.IsOver);
        Assert.AreEqual(1, w.LostCount);
        Assert.IsFalse(w.Won);
    }

    [TestMethod]
    public void PlayerEndsEarly_UnreleasedSproutlingsRemain_TheyCountAsLost()
    {
        var w = new World(Make(count: 5));
        Run(w, World.EntranceOpenTicks + 1);
        w.EndNow();
        Assert.IsTrue(w.IsOver);
        Assert.IsTrue(w.EndedEarly);
        Assert.AreEqual(5, w.LostCount);
    }

    [TestMethod]
    public void PaceAtLevelMinimum_PlayerLowersIt_StaysAtMinimum()
    {
        var w = new World(Make(pace: 40));
        w.ChangePace(-20);
        Assert.AreEqual(40, w.Pace);
        w.ChangePace(+100);
        Assert.AreEqual(99, w.Pace);
    }

    [TestMethod]
    public void NoJobsLeft_PlayerTriesToAssign_IsRefused()
    {
        var w = new World(Make(jobs: new Dictionary<Skill, int> { [Skill.Halt] = 0 }));
        var s = FirstWalking(w);
        Assert.IsFalse(w.TryAssign(s, Skill.Halt));
    }

    [TestMethod]
    public void TwoSproutlingsUnderCursor_PreferringAJob_PicksTheOneThatCanTakeIt()
    {
        var w = new World(Make(count: 2, pace: 99));
        var a = FirstWalking(w);
        w.TryAssign(a, Skill.Glide);
        var b = w.Walkers.Count > 1 ? w.Walkers[1] : null;
        RunUntil(w, () => w.Walkers.Count > 1, 50);
        b = w.Walkers[1];
        // stand both at the same spot for the hit test
        b.X = a.X; b.Y = a.Y;
        Assert.AreSame(b, w.WalkerAt(a.X, a.Y - 4, Skill.Glide));
    }
}

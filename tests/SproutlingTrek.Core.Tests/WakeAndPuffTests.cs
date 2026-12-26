using Moq;
using SproutlingTrek.Core;
using static SproutlingTrek.Core.Tests.TestLevels;

namespace SproutlingTrek.Core.Tests;

/// <summary>Waking a halter, bursting a stuck Sproutling and finishing early, in the simulation itself.</summary>
[TestClass]
public class WakeAndPuffTests
{
    private static World Halted(out Walker halter, int count = 1, Mock<IGameEvents>? events = null, (int, int)? exit = null, int needed = 1)
    {
        var w = new World(Make(count: count, exit: exit, needed: needed), events?.Object);
        halter = FirstWalking(w);
        Run(w, 40);
        Assert.IsTrue(w.TryAssign(halter, Skill.Halt));
        return w;
    }

    // ---- Wake ------------------------------------------------------------------------

    [TestMethod]
    public void Halter_Woken_WalksOnInTheDirectionItCameFrom()
    {
        var w = Halted(out var h);
        int x = h.X;
        Run(w, 20);
        Assert.AreEqual(x, h.X);

        Assert.IsTrue(w.TryAssign(h, Skill.Wake));
        Run(w, 10);

        Assert.AreEqual(WalkerState.Walking, h.State);
        Assert.AreEqual(x + 10, h.X);
    }

    [TestMethod]
    public void Halter_Woken_OthersArePastTheSpotWhereItStood()
    {
        var w = Halted(out var h, count: 2);
        var second = w.Walkers[1];
        int spot = h.X;
        RunUntil(w, () => second.Dir < 0, 300);
        w.TryAssign(h, Skill.Wake);
        RunUntil(w, () => second.X > spot + 5, 600);
        Assert.IsTrue(second.X > spot + 5);
    }

    [TestMethod]
    public void WalkingSproutling_Woken_IsRefused()
    {
        var w = new World(Make());
        Assert.IsFalse(w.TryAssign(FirstWalking(w), Skill.Wake));
    }

    [TestMethod]
    public void WokenHalter_ReachesTheDoor_CountsAsHome()
    {
        var w = Halted(out var h, exit: (300, 149));
        w.TryAssign(h, Skill.Wake);
        Run(w, 400);
        Assert.AreEqual(1, w.SavedCount);
        Assert.IsTrue(w.Won);
    }

    [TestMethod]
    public void WokenSproutling_HaltedAgain_SpendsAnotherHaltJobButWakingStaysFree()
    {
        var w = Halted(out var h);
        int left = w.SkillsLeft(Skill.Halt);
        w.TryAssign(h, Skill.Wake);
        Assert.IsTrue(w.TryAssign(h, Skill.Halt));
        Assert.AreEqual(left - 1, w.SkillsLeft(Skill.Halt));
        Assert.IsTrue(w.TryAssign(h, Skill.Wake));
    }

    [TestMethod]
    public void NoJobsInTheTrek_PuffAndWake_AreStillAvailable()
    {
        var w = new World(Make(jobs: new Dictionary<Skill, int>()));
        Assert.IsTrue(w.SkillsLeft(Skill.Wake) > 0);
        Assert.IsTrue(w.TryAssign(FirstWalking(w), Skill.Puff));
    }

    [TestMethod]
    public void HalterInACrowd_WakeSelected_CursorPicksTheHalter()
    {
        var w = Halted(out var h, count: 2);
        w.Walkers[1].X = h.X + 1;
        w.Walkers[1].Y = h.Y;
        Assert.AreSame(h, w.WalkerAt(h.X + 1, h.Y - 4, Skill.Wake));
    }

    // ---- Only halters left -------------------------------------------------------------

    [TestMethod]
    public void OnlyAHalterLeft_PlayerDoesNothing_TrekEndsAfterTheWaitAndNotAtTheTimeLimit()
    {
        var w = Halted(out _);
        w.Step();
        Assert.IsNotNull(w.HaltersOnlyTicksLeft);
        Run(w, World.HaltersOnlyTicks - 2);
        Assert.IsFalse(w.IsOver);
        w.Step();
        Assert.IsTrue(w.IsOver);
        Assert.IsTrue(w.TicksLeft > 0);
        Assert.AreEqual(1, w.LostCount);
    }

    [TestMethod]
    public void OnlyAHalterLeft_WokenAndHaltedAgain_TheWaitStartsOver()
    {
        var w = Halted(out var h);
        Run(w, 100);
        int before = w.HaltersOnlyTicksLeft!.Value;
        w.TryAssign(h, Skill.Wake);
        w.Step();
        Assert.IsNull(w.HaltersOnlyTicksLeft);
        w.TryAssign(h, Skill.Halt);
        w.Step();
        Assert.IsTrue(w.HaltersOnlyTicksLeft > before);
    }

    // ---- Puff ----------------------------------------------------------------------------

    [TestMethod]
    public void WalkingSproutling_Puffed_StandsStillThenBurstsAndIsLostOnce()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(count: 3), events.Object);
        var s = FirstWalking(w);
        int x = s.X;

        Assert.IsTrue(w.TryAssign(s, Skill.Puff));
        Run(w, World.SeedingTicks - 1);
        Assert.AreEqual(WalkerState.Seeding, s.State);
        Assert.AreEqual(0, w.LostCount);
        w.Step();

        Assert.AreEqual(WalkerState.Lost, s.State);
        Assert.AreEqual(1, w.LostCount);
        Assert.AreEqual(1, w.Bursts.Count);
        Assert.AreEqual(x, w.Bursts[0].X);
        events.Verify(e => e.Lost(s, LossKind.WentToSeed), Times.Once);
    }

    [TestMethod]
    public void Puffed_Bursts_GroundIsLeftAsItWas()
    {
        var w = new World(Make(count: 2));
        var s = FirstWalking(w);
        var before = w.Terrain.Snapshot();
        w.TryAssign(s, Skill.Puff);
        Run(w, World.SeedingTicks + 5);
        CollectionAssert.AreEqual(before, w.Terrain.Snapshot());
    }

    [TestMethod]
    public void Halter_Puffed_StopsBlockingAtOnce()
    {
        var w = Halted(out var h, count: 2);
        var second = w.Walkers[1];
        int spot = h.X;
        Assert.IsTrue(w.TryAssign(h, Skill.Puff));
        RunUntil(w, () => second.X > spot + 5, 200);
        Assert.IsTrue(second.X > spot + 5);
        Assert.AreEqual(1, second.Dir);
    }

    [TestMethod]
    public void LastSproutling_Puffed_TrekStaysOpenUntilTheBurstHasBeenSeenThenEnds()
    {
        var w = new World(Make());
        w.TryAssign(FirstWalking(w), Skill.Puff);
        Run(w, World.SeedingTicks);
        Assert.AreEqual(1, w.LostCount);
        Assert.IsFalse(w.IsOver);
        Run(w, World.BurstShowTicks);
        Assert.IsTrue(w.IsOver);
        Assert.AreEqual(1, w.LostCount);
    }

    [TestMethod]
    public void PuffingSproutling_GivenAnotherJob_IsRefused()
    {
        var w = new World(Make());
        var s = FirstWalking(w);
        w.TryAssign(s, Skill.Puff);
        foreach (var job in Skills.OnBar) Assert.IsFalse(w.CanAssign(s, job), job.ToString());
    }

    [TestMethod]
    public void FallingSproutling_Puffed_DriftsDownAndBurstsWithoutASplat()
    {
        var events = new Mock<IGameEvents>();
        var w = new World(Make(entrance: (100, 20)), events.Object);
        Run(w, World.EntranceOpenTicks + 20);
        var s = w.Walkers[0];
        Assert.AreEqual(WalkerState.Falling, s.State);
        Assert.IsTrue(w.TryAssign(s, Skill.Puff));
        Run(w, World.SeedingTicks + 2);
        events.Verify(e => e.Lost(s, LossKind.WentToSeed), Times.Once);
        events.Verify(e => e.Lost(s, LossKind.Splat), Times.Never);
    }

    [TestMethod]
    public void SproutlingInTheDoorway_Puffed_IsRefused()
    {
        var w = new World(Make(exit: (150, 149)));
        var s = FirstWalking(w);
        RunUntil(w, () => s.State == WalkerState.Exiting, 200);
        Assert.IsFalse(w.TryAssign(s, Skill.Puff));
    }

    [TestMethod]
    public void SproutlingStuckInAStonePit_Puffed_IsRemovedAndTheTrekCanEnd()
    {
        var w = new World(Make(t =>
        {
            t.FillRect(150, 150, 40, 30, Material.Empty);
            t.FillRect(146, 150, 4, 40, Material.Stone);
            t.FillRect(190, 150, 4, 40, Material.Stone);
            t.FillRect(150, 180, 40, 10, Material.Stone);
        }));
        var s = FirstWalking(w);
        Run(w, 600);
        Assert.IsTrue(s.X is >= 150 and < 190 && s.Y == 179, "should be walking up and down in the pit");
        w.TryAssign(s, Skill.Puff);
        Run(w, World.SeedingTicks + World.BurstShowTicks);
        Assert.IsTrue(w.IsOver);
    }

    // ---- Finishing early -----------------------------------------------------------------

    [TestMethod]
    public void SproutlingInTheDoorway_PlayerFinishesEarly_ItCountsAsHome()
    {
        var w = new World(Make(exit: (150, 149)));
        var s = FirstWalking(w);
        RunUntil(w, () => s.State == WalkerState.Exiting, 200);
        Assert.AreEqual(1, w.HomeNow);
        w.EndNow();
        Assert.AreEqual(1, w.SavedCount);
        Assert.AreEqual(0, w.LostCount);
        Assert.IsTrue(w.Won);
    }

    [TestMethod]
    public void HalterAndPuffingAndUnreleased_PlayerFinishesEarly_EachIsLostExactlyOnce()
    {
        var w = Halted(out _, count: 60);
        w.TryAssign(w.Walkers[1], Skill.Puff);
        w.Step();
        w.EndNow();
        w.EndNow();
        Assert.AreEqual(60, w.LostCount + w.SavedCount);
        Assert.AreEqual(60, w.LostCount);
    }

    [TestMethod]
    public void TrekFinishedEarly_SteppedAgain_NothingChanges()
    {
        var w = new World(Make(count: 3));
        FirstWalking(w);
        w.EndNow();
        int tick = w.Tick;
        w.Step();
        Assert.AreEqual(tick, w.Tick);
        Assert.AreEqual(3, w.LostCount);
    }
}

using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>
/// The treks that need a halter for a while: each has a scripted solution, and each is checked to be
/// out of reach when the halter is never woken, burst instead, or not used at all.
/// </summary>
[TestClass]
public class TemporaryBlockingTests
{
    private const int WaitForMe = 10, SoftLanding = 11, OneAtATime = 12;

    private enum Release { Wake, Never, Puff }

    /// <summary>
    /// Steps a trek to its end. The first Sproutling out is the worker and <paramref name="work"/> steers it.
    /// The second is halted once <paramref name="holdAt"/> says so, and let go when the work is done.
    /// </summary>
    private static World Play(int level, Action<World, Walker> work, Func<Walker, bool>? holdAt, Func<World, Walker, bool> done, Release release)
    {
        var world = new World(Levels.All[level]);
        Walker? halter = null;
        bool released = false;
        while (!world.IsOver)
        {
            world.Step();
            if (world.Walkers.Count == 0) continue;
            var worker = world.Walkers[0];
            work(world, worker);
            if (halter is null && holdAt is not null && world.Walkers.Count > 1 && holdAt(world.Walkers[1]) && world.TryAssign(world.Walkers[1], Skill.Halt))
                halter = world.Walkers[1];
            if (halter is not null && !released && release != Release.Never && done(world, worker))
                released = world.TryAssign(halter, release == Release.Wake ? Skill.Wake : Skill.Puff);
        }
        return world;
    }

    private static bool IsWalking(Walker w, int dir) => w.State == WalkerState.Walking && w.Dir == dir;

    private static World PlayWaitForMe(Release release, bool hold = true, int plankAt = 256) => Play(WaitForMe,
        (world, w) => { if (IsWalking(w, 1) && w.X >= plankAt && w.X < 260) world.TryAssign(w, Skill.Plank); },
        hold ? w => IsWalking(w, 1) && w.X >= 180 : null,
        (_, w) => w.X >= 284 || !w.IsActive, release);

    private static World PlaySoftLanding(Release release, bool hold = true, int plankAt = 410) => Play(SoftLanding,
        (world, w) =>
        {
            if (!w.CanGlide) world.TryAssign(w, Skill.Glide);
            if (IsWalking(w, -1) && w.Y > 150 && w.X <= plankAt && w.X > plankAt - 5) world.TryAssign(w, Skill.Plank);
        },
        hold ? w => IsWalking(w, 1) && w.X >= 340 : null,
        (_, w) => (w.Dir < 0 && w.Y > 150 && w.X < 380) || !w.IsActive, release);

    private static World PlayOneAtATime(Release release, bool hold = true, int tunnelFromTick = 0, int secondPlankLeft = 0) => Play(OneAtATime,
        (world, w) =>
        {
            if (world.Tick >= tunnelFromTick && IsWalking(w, 1) && w.X is >= 88 and < 100) world.TryAssign(w, Skill.Tunnel);
            if (IsWalking(w, 1) && w.X is >= 227 and < 230) world.TryAssign(w, Skill.Plank);
            if (w.X > 232 && (w.State == WalkerState.Shrugging || (w.State == WalkerState.Planking && w.PlanksLeft <= secondPlankLeft)))
                world.TryAssign(w, Skill.Plank);
        },
        hold ? w => IsWalking(w, 1) && w.X >= 82 : null,
        (_, w) => w.X >= 274 || !w.IsActive, release);

    [TestMethod]
    public void WaitForMe_SecondHaltsUntilTheBridgeIsDone_EveryoneGetsHome() => AssertAllHome(PlayWaitForMe(Release.Wake));

    [TestMethod]
    public void SoftLanding_SecondHaltsUntilTheRampIsLaid_EveryoneGetsHome() => AssertAllHome(PlaySoftLanding(Release.Wake));

    [TestMethod]
    public void OneAtATime_SecondHaltsUntilTheWaterIsBridged_EveryoneGetsHome() => AssertAllHome(PlayOneAtATime(Release.Wake));

    [DataTestMethod]
    [DataRow(255)]
    [DataRow(258)]
    public void WaitForMe_BridgeStartedALittleEarlierOrLater_IsStillWon(int plankAt) => AssertAllHome(PlayWaitForMe(Release.Wake, plankAt: plankAt));

    [DataTestMethod]
    [DataRow(404)]
    [DataRow(414)]
    public void SoftLanding_RampStartedALittleOff_IsStillWon(int plankAt) => AssertAllHome(PlaySoftLanding(Release.Wake, plankAt: plankAt));

    [DataTestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    public void OneAtATime_SecondPlankJobGivenBeforeTheFirstRunsOut_IsStillWon(int left) => AssertAllHome(PlayOneAtATime(Release.Wake, secondPlankLeft: left));

    [TestMethod]
    public void TemporaryBlockingTreks_HalterNeverWoken_AreLost()
    {
        foreach (var w in new[] { PlayWaitForMe(Release.Never), PlaySoftLanding(Release.Never), PlayOneAtATime(Release.Never) })
            Assert.IsFalse(w.Won, $"{w.Level.Name} was won with the halter still standing");
    }

    [TestMethod]
    public void TemporaryBlockingTreks_HalterBurstInsteadOfWoken_AreLostByExactlyOne()
    {
        foreach (var w in new[] { PlayWaitForMe(Release.Puff), PlaySoftLanding(Release.Puff), PlayOneAtATime(Release.Puff) })
        {
            Assert.IsFalse(w.Won, $"{w.Level.Name} was won by bursting the halter");
            Assert.AreEqual(w.Level.Count - 1, w.SavedCount, w.Level.Name);
        }
    }

    [TestMethod]
    public void TemporaryBlockingTreks_Built_NeedEveryoneHomeSoAHalterCanNeverBeLeftBehind()
    {
        foreach (int i in new[] { WaitForMe, SoftLanding, OneAtATime })
        {
            var lvl = Levels.All[i];
            Assert.AreEqual(lvl.Count, lvl.Needed, lvl.Name);
            Assert.IsTrue(lvl.SkillCounts[Skill.Halt] > 0, lvl.Name);
        }
    }

    [TestMethod]
    public void WaitForMe_NobodyHalted_IsLostWhereverTheBridgeStarts()
    {
        for (int at = 60; at < 260; at++)
            Assert.IsFalse(PlayWaitForMe(Release.Wake, hold: false, plankAt: at).Won, $"won without a halter, bridge from {at}");
    }

    [TestMethod]
    public void SoftLanding_NobodyHalted_IsLostWhereverTheRampStarts()
    {
        for (int at = 392; at < 466; at += 2)
            Assert.IsFalse(PlaySoftLanding(Release.Wake, hold: false, plankAt: at).Won, $"won without a halter, ramp from {at}");
    }

    /// <summary>
    /// The clever way to try it without a halter: bunch everyone up by raising the pace, wait for them to walk
    /// away from the hill, and let whoever is nearest dig and build. Tried at many moments and several paces.
    /// </summary>
    [DataTestMethod]
    [DataRow(75)]
    [DataRow(90)]
    [DataRow(99)]
    public void OneAtATime_NobodyHaltedAndTheCrowdBunchedUp_IsLostWheneverTheTunnelStarts(int pace)
    {
        for (int tick = 0; tick < 900; tick += 4)
        {
            var world = new World(Levels.All[OneAtATime]);
            world.ChangePace(pace - world.Pace);
            while (!world.IsOver && world.LostCount == 0)
            {
                world.Step();
                foreach (var w in world.Walkers)
                {
                    if (world.Tick >= tick && IsWalking(w, 1) && w.X is >= 88 and < 100) world.TryAssign(w, Skill.Tunnel);
                    bool atTheEdge = IsWalking(w, 1) && w.X is >= 227 and < 230 && !world.Terrain.IsSolid(232, 164);
                    bool ranOut = w.X > 232 && (w.State == WalkerState.Shrugging || (w.State == WalkerState.Planking && w.PlanksLeft <= 1));
                    if (atTheEdge || ranOut) world.TryAssign(w, Skill.Plank);
                }
            }
            Assert.IsFalse(world.Won, $"won without a halter at pace {pace}, tunnel from tick {tick}");
        }
    }

    private static void AssertAllHome(World w) =>
        Assert.AreEqual(w.Level.Count, w.SavedCount, $"{w.Level.Name}: lost {w.LostCount}, {w.TicksLeft} ticks left");
}

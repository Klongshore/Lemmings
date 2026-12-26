using Moq;
using SproutlingTrek.Core;
using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core.Tests;

/// <summary>The finish question, the wider bottom bar and the new tools, through mouse and keys.</summary>
[TestClass]
public class FinishEarlyAndBarTests
{
    // middles of buttons on the bottom bar and in the question
    private const int BarY = 250, HaltX = 137, WakeX = 307, PuffX = 341, PauseX = 376, FinishX = 454;
    private const int YesX = 170, NoX = 310, QuestionY = 136;

    private static (Game Game, Mock<IProgressStore> Store, Mock<ISoundOut> Sound) Playing(params LevelDef[] levels)
    {
        var store = new Mock<IProgressStore>();
        store.Setup(s => s.Load()).Returns(new Progress());
        var sound = new Mock<ISoundOut>();
        var game = new Game(levels.Length > 0 ? levels : new[] { TestLevels.Make(count: 5), TestLevels.Make() }, store.Object, sound.Object);
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        return (game, store, sound);
    }

    private static Walker StepUntilWalking(Game game, int index = 0)
    {
        for (int i = 0; i < 400; i++)
        {
            game.StepOnce();
            var ws = game.World!.Walkers;
            if (ws.Count > index && ws[index].State == WalkerState.Walking) return ws[index];
        }
        Assert.Fail("No Sproutling started walking.");
        return null!;
    }

    private static void ClickOn(Game game, Walker w) => game.MouseDown(w.X, w.Y - 4, false);

    [TestMethod]
    public void FinishButton_Clicked_AsksAndTheTrekStandsStill()
    {
        var (game, _, _) = Playing();
        StepUntilWalking(game);
        int tick = game.World!.Tick;
        game.MouseDown(FinishX, BarY, false);
        game.Advance(0.2);
        Assert.IsTrue(game.AskingToFinish);
        Assert.AreEqual(Screen.Playing, game.Screen);
        Assert.AreEqual(tick, game.World.Tick);
    }

    [TestMethod]
    public void FinishQuestion_YesClicked_ShowsResults()
    {
        var (game, _, _) = Playing();
        StepUntilWalking(game);
        game.MouseDown(FinishX, BarY, false);
        game.MouseDown(YesX, QuestionY, false);
        Assert.AreEqual(Screen.Results, game.Screen);
        Assert.IsTrue(game.World!.EndedEarly);
    }

    [TestMethod]
    public void FinishQuestion_KeepGoingClicked_TrekCarriesOn()
    {
        var (game, _, _) = Playing();
        game.KeyDown(GameKey.End);
        game.MouseDown(NoX, QuestionY, false);
        game.Advance(0.2);
        Assert.IsFalse(game.AskingToFinish);
        Assert.AreEqual(4, game.World!.Tick);
    }

    [TestMethod]
    public void FinishButton_ClickedTwiceInARow_StillWaitsForAnAnswer()
    {
        var (game, _, _) = Playing();
        game.MouseDown(FinishX, BarY, false);
        game.MouseDown(FinishX, BarY, false);
        Assert.AreEqual(Screen.Playing, game.Screen);
        Assert.IsTrue(game.AskingToFinish);
    }

    [TestMethod]
    public void FinishQuestion_EscapePressed_StaysInTheTrek()
    {
        var (game, _, _) = Playing();
        game.KeyDown(GameKey.End);
        game.KeyDown(GameKey.Escape);
        Assert.IsFalse(game.AskingToFinish);
        Assert.AreEqual(Screen.Playing, game.Screen);
    }

    [TestMethod]
    public void PausedTrek_FinishTurnedDown_IsStillPaused()
    {
        var (game, _, _) = Playing();
        game.KeyDown(GameKey.Pause);
        game.KeyDown(GameKey.End);
        game.KeyDown(GameKey.Escape);
        Assert.IsTrue(game.Paused);
    }

    [TestMethod]
    public void PausedTrek_FinishConfirmed_ShowsResults()
    {
        var (game, _, _) = Playing();
        game.KeyDown(GameKey.Pause);
        game.KeyDown(GameKey.End);
        game.KeyDown(GameKey.End);
        Assert.AreEqual(Screen.Results, game.Screen);
    }

    [TestMethod]
    public void FinishQuestionShowing_FieldAndJobKeysUsed_NothingHappens()
    {
        var (game, _, _) = Playing();
        var s = StepUntilWalking(game);
        game.KeyDown(GameKey.Skill3);
        game.KeyDown(GameKey.End);
        ClickOn(game, s);
        game.KeyDown(GameKey.Skill9);
        Assert.AreEqual(WalkerState.Walking, s.State);
        Assert.AreEqual(Skill.Halt, game.SelectedSkill);
    }

    [TestMethod]
    public void EnoughHome_PlayerFinishesEarly_TrekIsWonAndTheNextOneOpens()
    {
        var level = TestLevels.Make(count: 40, needed: 1, exit: (150, 149), pace: 50);
        var (game, store, sound) = Playing(level, level);
        for (int i = 0; i < 600 && game.World!.SavedCount == 0; i++) game.StepOnce();
        Assert.AreEqual(Screen.Playing, game.Screen);

        game.KeyDown(GameKey.End);
        game.KeyDown(GameKey.Enter);

        Assert.AreEqual(Screen.Results, game.Screen);
        Assert.AreEqual(2, game.Progress.Unlocked);
        store.Verify(s => s.Save(It.IsAny<Progress>()), Times.Once);
        sound.Verify(s => s.Play(SoundId.Win), Times.Once);
    }

    [TestMethod]
    public void NotEnoughHome_PlayerFinishesEarly_NothingIsUnlocked()
    {
        var (game, store, _) = Playing();
        game.KeyDown(GameKey.End);
        game.KeyDown(GameKey.End);
        Assert.AreEqual(1, game.Progress.Unlocked);
        store.Verify(s => s.Save(It.IsAny<Progress>()), Times.Never);
    }

    [TestMethod]
    public void HalterStanding_WakeButtonThenHalterClicked_ItWalksAgain()
    {
        var (game, _, sound) = Playing();
        var s = StepUntilWalking(game);
        game.MouseDown(HaltX, BarY, false);
        ClickOn(game, s);
        Assert.AreEqual(WalkerState.Halting, s.State);

        game.MouseDown(WakeX, BarY, false);
        ClickOn(game, s);

        Assert.AreEqual(WalkerState.Walking, s.State);
        sound.Verify(x => x.Play(SoundId.Wake), Times.Once);
    }

    [TestMethod]
    public void PausedTrek_PuffButtonThenSproutlingClicked_ItPuffsUpOnlyOnceTheTrekRuns()
    {
        var (game, _, sound) = Playing();
        var s = StepUntilWalking(game);
        game.MouseDown(PauseX, BarY, false);
        Assert.IsTrue(game.Paused);
        game.MouseDown(PuffX, BarY, false);
        ClickOn(game, s);
        game.Advance(0.25);
        Assert.AreEqual(WalkerState.Seeding, s.State);
        Assert.AreEqual(0, s.StateTicks);

        game.KeyDown(GameKey.Pause);
        for (int i = 0; i < 10; i++) game.Advance(0.25);

        Assert.AreEqual(WalkerState.Lost, s.State);
        sound.Verify(x => x.Play(SoundId.Puff), Times.Once);
    }

    [TestMethod]
    public void EveryBarPosition_Clicked_ReactsWithoutThrowing()
    {
        for (int x = 0; x < Game.ScreenWidth; x++)
        {
            var (game, _, _) = Playing();
            game.MouseDown(x, BarY, false);
            Assert.AreEqual(Screen.Playing, game.Screen, $"x {x}");
        }
    }

    [DataTestMethod]
    [DataRow(GameKey.Skill8, Skill.Wake)]
    [DataRow(GameKey.Skill9, Skill.Puff)]
    public void Playing_NewToolKeyPressed_SelectsIt(GameKey key, Skill expected)
    {
        var (game, _, _) = Playing();
        game.KeyDown(key);
        Assert.AreEqual(expected, game.SelectedSkill);
    }

    [TestMethod]
    public void FirstJobSelected_WheelTurnedBack_WrapsRoundToPuff()
    {
        var (game, _, _) = Playing();
        game.KeyDown(GameKey.Skill1);
        game.Wheel(1);
        Assert.AreEqual(Skill.Puff, game.SelectedSkill);
        game.Wheel(-1);
        Assert.AreEqual(Skill.Glide, game.SelectedSkill);
    }

    [TestMethod]
    public void ProgressFromTheTenTrekVersion_AllTenWon_TrekElevenIsOpen()
    {
        var old = new Progress { Unlocked = 10 };
        for (int i = 0; i < 10; i++) old.BestPercent[i] = 90;
        var store = new Mock<IProgressStore>();
        store.Setup(s => s.Load()).Returns(old);
        var game = new Game(Levels.All, store.Object, new Mock<ISoundOut>().Object);
        Assert.AreEqual(11, game.Progress.Unlocked);
    }

    [TestMethod]
    public void ProgressFromTheTenTrekVersion_TenthNotWonYet_TrekElevenStaysLocked()
    {
        var old = new Progress { Unlocked = 10 };
        old.BestPercent[8] = 90;
        var store = new Mock<IProgressStore>();
        store.Setup(s => s.Load()).Returns(old);
        var game = new Game(Levels.All, store.Object, new Mock<ISoundOut>().Object);
        Assert.AreEqual(10, game.Progress.Unlocked);
    }

    [TestMethod]
    public void PuffQuestionAndBanner_Rendered_DrawWithoutThrowingAtTheEdges()
    {
        var c = new Canvas(Game.ScreenWidth, Game.ScreenHeight);
        foreach (var entrance in new[] { (2, 145), (477, 145) })
        {
            var (game, _, _) = Playing(TestLevels.Make(count: 2, entrance: entrance));
            var s = StepUntilWalking(game);
            game.KeyDown(GameKey.Skill9);
            ClickOn(game, s);
            for (int i = 0; i < 130; i++) { game.StepOnce(); game.Render(c); }
            game.KeyDown(GameKey.End);
            game.Render(c);
        }
    }

    [DataTestMethod]
    [DataRow(SoundId.Wake)]
    [DataRow(SoundId.Puff)]
    public void NewSounds_Made_AreAudibleAndInRange(SoundId id)
    {
        var data = SoundSynth.Make(id);
        Assert.IsTrue(data.Any(v => Math.Abs(v) > 0.05));
        Assert.IsTrue(data.All(v => Math.Abs(v) <= 1.0));
    }
}

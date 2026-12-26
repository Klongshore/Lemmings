using Moq;
using SproutlingTrek.Core;
using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core.Tests;

[TestClass]
public class GameTests
{
    private static (Game Game, Mock<IProgressStore> Store, Mock<ISoundOut> Sound) Create(Progress? progress = null, IReadOnlyList<LevelDef>? levels = null)
    {
        var store = new Mock<IProgressStore>();
        store.Setup(s => s.Load()).Returns(progress ?? new Progress());
        var sound = new Mock<ISoundOut>();
        sound.SetupProperty(s => s.SoundOn);
        sound.SetupProperty(s => s.MusicOn);
        var game = new Game(levels ?? Levels.All, store.Object, sound.Object);
        return (game, store, sound);
    }

    private static LevelDef EasyWin() => TestLevels.Make(exit: (150, 149));

    [TestMethod]
    public void NewGame_Started_ShowsTitleScreen()
    {
        var (game, _, _) = Create();
        Assert.AreEqual(Screen.Title, game.Screen);
    }

    [TestMethod]
    public void TitleScreen_EnterPressed_ShowsLevelSelect()
    {
        var (game, _, _) = Create();
        game.KeyDown(GameKey.Enter);
        Assert.AreEqual(Screen.LevelSelect, game.Screen);
    }

    [TestMethod]
    public void LockedLevel_Clicked_PlaysDeniedSoundAndStaysOnLevelSelect()
    {
        var (game, _, sound) = Create();
        game.KeyDown(GameKey.Enter);
        // second card in the first row
        game.MouseDown(170, 60, false);
        Assert.AreEqual(Screen.LevelSelect, game.Screen);
        sound.Verify(s => s.Play(SoundId.Denied), Times.Once);
    }

    [TestMethod]
    public void UnlockedLevel_Clicked_ShowsItsIntro()
    {
        var (game, _, _) = Create();
        game.KeyDown(GameKey.Enter);
        game.MouseDown(40, 60, false);
        Assert.AreEqual(Screen.Intro, game.Screen);
        Assert.AreEqual(0, game.LevelIndex);
    }

    [TestMethod]
    public void LevelWon_ResultsShown_NextLevelUnlockedAndSaved()
    {
        var (game, store, sound) = Create(levels: new[] { EasyWin(), EasyWin() });
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        for (int i = 0; i < 400 && game.Screen == Screen.Playing; i++) game.StepOnce();
        Assert.AreEqual(Screen.Results, game.Screen);
        Assert.AreEqual(2, game.Progress.Unlocked);
        Assert.AreEqual(100, game.Progress.BestPercent[0]);
        store.Verify(s => s.Save(It.Is<Progress>(p => p.Unlocked == 2)), Times.Once);
        sound.Verify(s => s.Play(SoundId.Win), Times.Once);
    }

    [TestMethod]
    public void LevelLost_ResultsShown_NothingIsUnlocked()
    {
        var lose = TestLevels.Make(timeSeconds: 2);
        var (game, store, sound) = Create(levels: new[] { lose, lose });
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        for (int i = 0; i < 400 && game.Screen == Screen.Playing; i++) game.StepOnce();
        Assert.AreEqual(Screen.Results, game.Screen);
        Assert.AreEqual(1, game.Progress.Unlocked);
        store.Verify(s => s.Save(It.IsAny<Progress>()), Times.Never);
        sound.Verify(s => s.Play(SoundId.Lose), Times.Once);
    }

    [TestMethod]
    public void Playing_SkillKeyPressed_SelectsThatJob()
    {
        var (game, _, _) = Create();
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        game.KeyDown(GameKey.Skill5);
        Assert.AreEqual(Skill.Burrow, game.SelectedSkill);
    }

    [TestMethod]
    public void Playing_PausePressed_SimulationStops()
    {
        var (game, _, _) = Create();
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        game.KeyDown(GameKey.Pause);
        game.Advance(0.2);
        Assert.AreEqual(0, game.World!.Tick);
    }

    [TestMethod]
    public void Playing_FastOn_RunsThreeTimesAsManyTicks()
    {
        var (game, _, _) = Create();
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        game.KeyDown(GameKey.Fast);
        game.Advance(0.1);
        Assert.AreEqual(6, game.World!.Tick);
    }

    [TestMethod]
    public void EndPressedOnce_LevelKeepsRunning_SecondPressEndsIt()
    {
        var (game, _, _) = Create();
        game.StartLevel(0);
        game.KeyDown(GameKey.Enter);
        game.KeyDown(GameKey.End);
        Assert.AreEqual(Screen.Playing, game.Screen);
        game.KeyDown(GameKey.End);
        Assert.AreEqual(Screen.Results, game.Screen);
    }

    [TestMethod]
    public void SoundToggled_ProgressSaved_SoundOutTurnedOff()
    {
        var (game, store, sound) = Create();
        game.KeyDown(GameKey.ToggleSound);
        Assert.IsFalse(sound.Object.SoundOn);
        store.Verify(s => s.Save(It.Is<Progress>(p => !p.SoundOn)), Times.Once);
    }

    [TestMethod]
    public void EveryScreen_Rendered_DrawsWithoutThrowing()
    {
        var (game, _, _) = Create();
        var c = new Canvas(Game.ScreenWidth, Game.ScreenHeight);
        game.MouseMove(100, 100);
        game.Render(c);
        game.KeyDown(GameKey.Help); game.Render(c);
        game.KeyDown(GameKey.Enter); game.KeyDown(GameKey.Enter); game.Render(c);
        for (int i = 0; i < Levels.All.Count; i++)
        {
            game.StartLevel(i); game.Render(c);
            game.KeyDown(GameKey.Enter);
            for (int t = 0; t < 120; t++) game.StepOnce();
            game.Render(c);
            game.KeyDown(GameKey.End); game.KeyDown(GameKey.End);
            game.Render(c);
        }
        Assert.AreEqual(Screen.Results, game.Screen);
    }

    [TestMethod]
    public void SavedProgress_Serialized_RoundTripsThroughText()
    {
        var p = new Progress { Unlocked = 4, SoundOn = false, MusicOn = true };
        p.BestPercent[2] = 85;
        var back = Progress.Parse(p.Serialize());
        Assert.AreEqual(4, back.Unlocked);
        Assert.IsFalse(back.SoundOn);
        Assert.IsTrue(back.MusicOn);
        Assert.AreEqual(85, back.BestPercent[2]);
    }

    [TestMethod]
    public void BrokenProgressText_Parsed_FallsBackToDefaults()
    {
        var p = Progress.Parse("unlocked=banana\nbestx=3\n");
        Assert.AreEqual(1, p.Unlocked);
        Assert.AreEqual(0, p.BestPercent.Count);
    }

    [TestMethod]
    public void MixerWithMusicAndEffects_Filled_ProducesAudibleSamplesInRange()
    {
        var m = new Mixer();
        m.Play(SoundId.Saved);
        var buf = new short[4096];
        m.Fill(buf);
        Assert.IsTrue(buf.Any(s => s != 0));
    }

    [TestMethod]
    public void MixerWithEverythingOff_Filled_IsSilent()
    {
        var m = new Mixer { SoundOn = false, MusicOn = false };
        m.Play(SoundId.Saved);
        var buf = new short[2048];
        m.Fill(buf);
        Assert.IsTrue(buf.All(s => s == 0));
    }

    [TestMethod]
    public void LongSentence_Wrapped_EveryLineFitsTheWidth()
    {
        var lines = PixelFont.Wrap("GIVE PLANK TO THE FIRST SPROUTLING RIGHT AT THE EDGE OF THE GAP", 100);
        Assert.IsTrue(lines.Count > 1);
        Assert.IsTrue(lines.All(l => PixelFont.Measure(l) <= 100));
    }
}

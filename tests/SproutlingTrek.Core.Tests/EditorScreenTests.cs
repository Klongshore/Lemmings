using Moq;
using SproutlingTrek.Core;
using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core.Tests;

/// <summary>Adding, changing and removing levels with the mouse and keys, as a player would.</summary>
[TestClass]
public class EditorScreenTests
{
    // middles of buttons
    private const int ListY = 255, BackX = 30, NewX = 95, EditX = 152, CopyX = 196, RemoveX = 255, OriginalX = 325;
    private const int Row1 = 241, Row2 = 259, SettingsX = 273, TestX = 348, SaveX = 399, ExitX = 456, DoorX = 81;

    private readonly MemoryLevelStore _levels = new();
    private readonly Progress _progress = new();
    private readonly Mock<IProgressStore> _store = new();
    private readonly Canvas _canvas = new(Game.ScreenWidth, Game.ScreenHeight);

    private Game NewGame(ILevelStore? levels = null)
    {
        _store.Setup(s => s.Load()).Returns(_progress);
        var game = new Game(Levels.All, _store.Object, new Mock<ISoundOut>().Object, levels ?? _levels);
        game.OpenWorkshop();
        return game;
    }

    private static void Click(Game g, int x, int y)
    {
        g.MouseDown(x, y, false);
        g.MouseUp(x, y);
    }

    private static void ClickCard(Game g, int i) => Click(g, 60 + i % 4 * 116, 60 + i / 4 * 49);

    /// <summary>Presses the first, second or last button of the question that is showing.</summary>
    private static void AnswerWith(Game g, int button, int of)
    {
        Assert.IsTrue(g.IsAsking);
        int x = 240 + (int)((button - (of - 1) / 2.0) * 118);
        for (int y = 60; y < 220 && g.IsAsking; y += 4) Click(g, x, y);
        Assert.IsFalse(g.IsAsking);
    }

    private static void Draw(Game g) { Click(g, 30, Row1); g.MouseDown(250, 150, false); g.MouseMove(270, 150); g.MouseUp(270, 150); }

    [TestMethod]
    public void TitleScreen_EditLevelsClicked_ShowsTheList()
    {
        var game = new Game(Levels.All, new MemoryProgressStore(), new SilentSound());
        Click(game, 240, 222);
        Assert.AreEqual(Screen.Workshop, game.Screen);
        Click(game, BackX, ListY);
        Assert.AreEqual(Screen.LevelSelect, game.Screen);
        Click(game, 425, ListY);
        Assert.AreEqual(Screen.Workshop, game.Screen);
    }

    [TestMethod]
    public void NewLevel_DrawnNamedAndSaved_CanBePlayedFromTheListAfterARestart()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Draw(game);
        Click(game, SettingsX, Row2);
        Assert.AreEqual(Screen.Setup, game.Screen);
        Click(game, 210, 38);
        for (int i = 0; i < 8; i++) game.TextInput('\b');
        foreach (char c in "Small Hill") game.TextInput(c);
        Click(game, 240, 250);
        Click(game, SaveX, Row2);
        Click(game, ExitX, Row2);
        Assert.AreEqual(Screen.Workshop, game.Screen);

        var again = NewGame();
        var level = again.Book.Playable[^1];
        Assert.AreEqual("Small Hill", level.Name);
        Assert.AreEqual(Material.Earth, level.Def!.CreateTerrain().Get(260, 150));
        again.KeyDown(GameKey.Escape);
        ClickCard(again, 13);
        Assert.AreEqual(Screen.Intro, again.Screen);
        Assert.AreEqual("Small Hill", again.World!.Level.Name);
    }

    [TestMethod]
    public void SavedLevel_EditedAndSaved_IsUpdatedInPlaceAndItsOldResultGoes()
    {
        var game = NewGame();
        var id = game.Book.Save(null, LevelData.Blank())!;
        _progress.OwnBest[id] = 90;
        ClickCard(game, 13);
        Click(game, EditX, ListY);
        Draw(game);
        game.KeyDown(GameKey.Save);
        Assert.AreEqual(1, game.Book.All.Count(e => e.IsOwn));
        Assert.AreEqual(Material.Earth, game.Book.Find(id)!.Def!.CreateTerrain().Get(260, 150));
        Assert.IsNull(game.Best(game.Book.Find(id)!));
    }

    [TestMethod]
    public void SavedLevel_OnlyRenamed_KeepsItsResult()
    {
        var game = NewGame();
        var id = game.Book.Save(null, LevelData.Blank())!;
        _progress.OwnBest[id] = 90;
        ClickCard(game, 13);
        Click(game, EditX, ListY);
        Click(game, SettingsX, Row2);
        Click(game, 210, 38);
        game.TextInput('!');
        game.KeyDown(GameKey.Enter);
        Click(game, 240, 250);
        game.KeyDown(GameKey.Save);
        Assert.AreEqual("My Level!", game.Book.Find(id)!.Name);
        Assert.AreEqual(90, game.Best(game.Book.Find(id)!));
    }

    [TestMethod]
    public void OwnLevel_RemoveClicked_GoesOnlyAfterTheQuestion()
    {
        var game = NewGame();
        game.Book.Save(null, LevelData.Blank());
        ClickCard(game, 13);
        Click(game, RemoveX, ListY);
        game.KeyDown(GameKey.Enter); // too easy to press: does nothing
        Assert.IsTrue(game.IsAsking);
        AnswerWith(game, 1, 2);
        Assert.AreEqual(14, game.Book.All.Count);

        Click(game, RemoveX, ListY);
        AnswerWith(game, 0, 2);
        Assert.AreEqual(13, game.Book.All.Count);
        Assert.IsNull(game.Chosen);
        Assert.AreEqual(13, NewGame().Book.All.Count);
    }

    [TestMethod]
    public void Trek_RemovedThenBroughtBack_LeavesTheListAndReturns()
    {
        var game = NewGame();
        ClickCard(game, 2);
        Click(game, RemoveX, ListY);
        AnswerWith(game, 0, 2);
        Assert.IsFalse(NewGame().Book.Playable.Any(e => e.Name == "Mind the Gap"));
        Click(game, EditX, ListY); // a removed trek can't be edited
        Assert.AreEqual(Screen.Workshop, game.Screen);
        Click(game, RemoveX, ListY);
        Assert.AreEqual("Mind the Gap", NewGame().Book.Playable[2].Name);
    }

    [TestMethod]
    public void Trek_ChangedThenOriginalWanted_ComesBackAfterTheQuestion()
    {
        var game = NewGame();
        ClickCard(game, 0);
        Click(game, OriginalX, ListY);
        Assert.IsFalse(game.IsAsking); // nothing to undo yet
        Click(game, EditX, ListY);
        Draw(game);
        game.KeyDown(GameKey.Save);
        game.KeyDown(GameKey.Escape);
        Assert.IsTrue(game.Chosen!.IsChanged);
        Click(game, OriginalX, ListY);
        AnswerWith(game, 0, 2);
        Assert.IsFalse(NewGame().Book.All[0].IsChanged);
    }

    [TestMethod]
    public void Trek_Copied_IsANewLevelOfYourOwnThatPlaysTheSame()
    {
        var game = NewGame();
        ClickCard(game, 3);
        Click(game, CopyX, ListY);
        var copy = game.Chosen!;
        Assert.IsTrue(copy.IsOwn);
        Assert.AreEqual("Copy of Leaf Drop", copy.Name);
        Assert.AreEqual(LevelText.PlayPart(LevelData.From(Levels.All[3])), LevelText.PlayPart(copy.ToData()));
    }

    [TestMethod]
    public void AllLevelsRemoved_Played_SaysSoInsteadOfFailing()
    {
        var game = NewGame();
        foreach (var e in game.Book.All.ToList()) game.Book.Remove(e.Id);
        game.KeyDown(GameKey.Escape);
        game.Render(_canvas);
        game.KeyDown(GameKey.Enter);
        game.StartLevel(0);
        ClickCard(game, 0);
        Assert.AreEqual(Screen.LevelSelect, game.Screen);
    }

    [TestMethod]
    public void UnsavedChanges_ExitPressed_AsksAndEachAnswerDoesWhatItSays()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Draw(game);
        Click(game, ExitX, Row2);
        AnswerWith(game, 2, 3); // keep editing
        Assert.AreEqual(Screen.Editor, game.Screen);
        game.KeyDown(GameKey.Escape);
        AnswerWith(game, 1, 3); // don't save
        Assert.AreEqual(Screen.Workshop, game.Screen);
        Assert.AreEqual(13, game.Book.All.Count);

        Click(game, NewX, ListY);
        Draw(game);
        Click(game, ExitX, Row2);
        AnswerWith(game, 0, 3); // save
        Assert.AreEqual(Screen.Workshop, game.Screen);
        Assert.AreEqual(14, game.Book.All.Count);
    }

    [TestMethod]
    public void NothingChanged_ExitPressed_LeavesWithoutAsking()
    {
        var game = NewGame();
        ClickCard(game, 5);
        Click(game, EditX, ListY);
        Click(game, ExitX, Row2);
        Assert.IsFalse(game.IsAsking);
        Assert.AreEqual(Screen.Workshop, game.Screen);
    }

    [TestMethod]
    public void WindowClosed_WithUnsavedChanges_WaitsForAnAnswer()
    {
        var game = NewGame();
        Assert.IsTrue(game.RequestClose());
        Click(game, NewX, ListY);
        Assert.IsTrue(game.RequestClose());
        Draw(game);
        Click(game, TestX, Row2); // even in the middle of a test play
        Assert.IsFalse(game.RequestClose());
        Assert.IsFalse(game.WantsQuit);
        AnswerWith(game, 0, 3);
        Assert.IsTrue(game.WantsQuit);
        Assert.AreEqual(14, NewGame().Book.All.Count);
    }

    [TestMethod]
    public void TestPlay_Won_ReturnsToTheEditorAndCountsForNothing()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Click(game, TestX, Row2);
        Assert.AreEqual(Screen.Playing, game.Screen);
        for (int i = 0; i < 6000 && game.Screen == Screen.Playing; i++) game.StepOnce();
        Assert.AreEqual(Screen.Results, game.Screen);
        Assert.IsTrue(game.World!.Won);
        game.Render(_canvas);
        game.KeyDown(GameKey.Restart);
        Assert.AreEqual(Screen.Playing, game.Screen);
        game.KeyDown(GameKey.Escape);
        Assert.AreEqual(Screen.Editor, game.Screen);
        Assert.IsFalse(game.Testing);
        Assert.AreEqual((0, 0), (_progress.OwnBest.Count, _progress.BestPercent.Count));
        _store.Verify(s => s.Save(It.IsAny<Progress>()), Times.Never);
    }

    [TestMethod]
    public void TestPlay_GroundDugAway_LeavesTheDrawingAsItWas()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        var before = LevelText.Write(game.Editor!.Data);
        Click(game, TestX, Row2);
        for (int i = 0; i < 100; i++) game.StepOnce();
        Assert.IsTrue(game.World!.TryAssign(game.World.Walkers[0], Skill.Burrow));
        for (int i = 0; i < 60; i++) game.StepOnce();
        game.KeyDown(GameKey.Escape);
        Assert.AreEqual(before, LevelText.Write(game.Editor.Data));
    }

    [TestMethod]
    public void DoorWithoutGround_TestedAndSaved_SaysWhyAndCanBeKeptAsUnfinished()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        for (int i = 0; i < 9; i++) game.Wheel(1);
        game.MouseDown(420, 180, true);
        game.MouseUp(420, 180);
        Click(game, TestX, Row2);
        Assert.AreEqual(Screen.Editor, game.Screen);
        AnswerWith(game, 0, 1);
        Click(game, SaveX, Row2);
        AnswerWith(game, 1, 2);
        Assert.AreEqual(13, game.Book.All.Count);
        Click(game, SaveX, Row2);
        AnswerWith(game, 0, 2);
        Assert.AreEqual(14, game.Book.All.Count);
        Assert.AreEqual(13, game.Book.Playable.Count);
    }

    [TestMethod]
    public void DiskFull_LevelSaved_SaysSoAndKeepsTheDrawingOpen()
    {
        var full = new Mock<ILevelStore>();
        full.Setup(s => s.Load()).Returns(new StoredLevels(new Dictionary<string, LevelData>(), new HashSet<string>(), Array.Empty<string>()));
        full.Setup(s => s.NewId()).Returns("my-1");
        var game = NewGame(full.Object);
        Click(game, NewX, ListY);
        Draw(game);
        Click(game, ExitX, Row2);
        Click(game, 122, 143); // save
        Assert.IsTrue(game.IsAsking);
        game.KeyDown(GameKey.Enter);
        Assert.AreEqual(Screen.Editor, game.Screen);
        Assert.IsTrue(game.Editor!.HasUnsavedChanges);
    }

    [TestMethod]
    public void UnreadableFiles_ListOpened_AreNamedOnce()
    {
        var store = new Mock<ILevelStore>();
        store.Setup(s => s.Load()).Returns(new StoredLevels(new Dictionary<string, LevelData>(), new HashSet<string>(),
            Enumerable.Range(1, 6).Select(i => $"file-{i}.txt: the map is missing").ToArray()));
        var game = NewGame(store.Object);
        Assert.IsTrue(game.IsAsking);
        game.Render(_canvas);
        game.KeyDown(GameKey.Enter);
        game.KeyDown(GameKey.Escape);
        game.OpenWorkshop();
        Assert.IsFalse(game.IsAsking);
    }

    [TestMethod]
    public void Typing_ShortcutLettersUsed_AreTextAndNothingElse()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Click(game, SettingsX, Row2);
        Click(game, 210, 38);
        Assert.IsTrue(game.IsTyping);
        bool sound = _progress.SoundOn;
        game.KeyDown(GameKey.ToggleSound);
        game.TextInput('s');
        Assert.AreEqual(sound, _progress.SoundOn);
        Assert.AreEqual("My Levels", game.Editor!.Data.Name);
        game.KeyDown(GameKey.TextHome);
        game.KeyDown(GameKey.TextDelete);
        game.KeyDown(GameKey.TextRight);
        game.TextInput('_'); // no such letter in the game's font
        game.TextInput('o');
        Assert.AreEqual("yo Levels", game.Editor.Data.Name);
    }

    [TestMethod]
    public void NameAndTip_TypedPastTheLimit_StopThere()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Click(game, SettingsX, Row2);
        Click(game, 210, 38);
        for (int i = 0; i < 50; i++) game.TextInput('x');
        Click(game, 100, 60);
        for (int i = 0; i < 300; i++) { game.TextInput(i % 9 == 8 ? ' ' : 'w'); game.Render(_canvas); }
        Assert.AreEqual(LevelData.MaxName, game.Editor!.Data.Name.Length);
        Assert.IsTrue(game.Editor.Data.Tip.Length <= LevelData.MaxTip);
        Click(game, 240, 250);
        Click(game, SaveX, Row2);
        Assert.IsFalse(game.Editor.HasUnsavedChanges);
        Assert.AreEqual(LevelText.Write(game.Editor.Data), LevelText.Write(_levels.Load().Levels.Values.Single()));
    }

    [TestMethod]
    public void NumberButton_HeldDown_KeepsGoingUntilLetGo()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Click(game, SettingsX, Row2);
        game.MouseDown(202, 128, false); // sproutlings +
        Assert.AreEqual(11, game.Editor!.Data.Count);
        for (int i = 0; i < 60; i++) game.Advance(0.02);
        int held = game.Editor.Data.Count;
        Assert.IsTrue(held > 20, held.ToString());
        game.MouseUp(202, 128);
        game.Advance(0.25);
        Assert.AreEqual(held, game.Editor.Data.Count);
    }

    [TestMethod]
    public void FewerSproutlingsThanNeeded_CountLowered_NeededFollows()
    {
        var game = NewGame();
        Click(game, NewX, ListY);
        Click(game, SettingsX, Row2);
        for (int i = 0; i < 20; i++) Click(game, 124, 128);
        Assert.AreEqual((1, 1), (game.Editor!.Data.Count, game.Editor.Data.Needed));
    }

    [TestMethod]
    public void MoreThanOnePageOfLevels_ArrowsAndWheelUsed_ReachThemAll()
    {
        var game = NewGame();
        for (int i = 0; i < 20; i++) game.Book.Save(null, LevelData.Blank());
        Click(game, 461, ListY);
        Click(game, 461, ListY);
        Click(game, 461, ListY);
        ClickCard(game, 0);
        Assert.AreSame(game.Book.All[32], game.Chosen);
        game.Wheel(1);
        ClickCard(game, 1);
        Assert.AreSame(game.Book.All[17], game.Chosen);
        game.KeyDown(GameKey.Escape);
        ClickCard(game, 1);
        Assert.AreEqual(17, game.LevelIndex);
    }

    [TestMethod]
    public void EveryPlaceOnEveryEditorScreen_ClickedAndDrawn_NeverThrows()
    {
        var rng = new Random(3);
        var game = NewGame();
        var keys = Enum.GetValues<GameKey>();
        var seen = new HashSet<Screen>();
        for (int i = 0; i < 6000; i++)
        {
            int x = rng.Next(-20, 500), y = rng.Next(3) == 0 ? rng.Next(230, 270) : rng.Next(-20, 290);
            switch (rng.Next(9))
            {
                case 0: game.KeyDown(keys[rng.Next(keys.Length)]); break;
                case 1: game.Wheel(rng.Next(-2, 3)); break;
                case 2: game.TextInput((char)rng.Next(0, 130)); break;
                case 3: game.MouseMove(x, y); break;
                case 4: game.MouseUp(x, y); break;
                case 5: game.Advance(0.1); break;
                default: game.MouseDown(x, y, rng.Next(6) == 0); break;
            }
            if (game.Screen == Screen.Title) game.OpenWorkshop();
            seen.Add(game.Screen);
            if (i % 25 == 0) game.Render(_canvas);
        }
        foreach (var s in new[] { Screen.Workshop, Screen.Editor, Screen.Setup, Screen.EditorHelp, Screen.Playing }) Assert.IsTrue(seen.Contains(s), s.ToString());
        foreach (var level in _levels.Load().Levels.Values) Assert.IsNotNull(LevelText.Read(LevelText.Write(level), out _));
    }
}

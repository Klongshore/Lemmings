using Moq;
using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>The list of built-in and own levels, and which result belongs to which of them.</summary>
[TestClass]
public class LevelBookTests
{
    private static LevelData Named(string name)
    {
        var level = LevelData.Blank();
        level.Name = name;
        return level;
    }

    private static string[] Names(IEnumerable<LevelEntry> entries) => entries.Select(e => e.Name).ToArray();

    [TestMethod]
    public void OwnLevelsAdded_Listed_ComeAfterTheTreksInOrder()
    {
        var book = new LevelBook(Levels.All, new MemoryLevelStore());
        book.Save(null, Named("First"));
        book.Save(null, Named("Second"));
        Assert.AreEqual(15, book.Playable.Count);
        CollectionAssert.AreEqual(new[] { "One at a Time", "First", "Second" }, Names(book.All.Skip(12)));
    }

    [TestMethod]
    public void OwnLevelSavedAgain_Listed_IsChangedAndNotDoubled()
    {
        var book = new LevelBook(Levels.All, new MemoryLevelStore());
        var id = book.Save(null, Named("First"));
        Assert.AreEqual(id, book.Save(id, Named("Better")));
        CollectionAssert.AreEqual(new[] { "Better" }, Names(book.All.Where(e => e.IsOwn)));
    }

    [TestMethod]
    public void TrekChanged_OriginalBroughtBack_IsAsItWas()
    {
        var store = new MemoryLevelStore();
        var book = new LevelBook(Levels.All, store);
        book.Save("trek-05", Named("Mine"));
        Assert.AreEqual("Mine", new LevelBook(Levels.All, store).All[4].Name);
        Assert.IsTrue(book.All[4].IsChanged);

        Assert.IsTrue(book.RestoreOriginal("trek-05"));

        Assert.AreSame(Levels.All[4], book.All[4].Def);
        Assert.IsFalse(new LevelBook(Levels.All, store).All[4].IsChanged);
    }

    [TestMethod]
    public void TrekSavedWithoutAnyChange_Listed_IsStillTheOriginal()
    {
        var book = new LevelBook(Levels.All, new MemoryLevelStore());
        book.Save("trek-05", book.All[4].ToData());
        Assert.IsFalse(book.All[4].IsChanged);
    }

    [TestMethod]
    public void ChangedTrekRemoved_BroughtBack_KeepsTheChange()
    {
        var store = new MemoryLevelStore();
        var book = new LevelBook(Levels.All, store);
        book.Save("trek-05", Named("Mine"));
        book.Remove("trek-05");
        Assert.AreEqual(12, book.Playable.Count);
        Assert.IsTrue(new LevelBook(Levels.All, store).All[4].IsRemoved);
        book.BringBack("trek-05");
        Assert.AreEqual("Mine", book.Playable[4].Name);
    }

    [TestMethod]
    public void StoreFails_AnyChangeTried_ListStaysAsItWas()
    {
        var store = new Mock<ILevelStore>();
        var own = new Dictionary<string, LevelData> { ["my-1"] = Named("Own"), ["trek-02"] = Named("Two") };
        store.Setup(s => s.Load()).Returns(new StoredLevels(own, new HashSet<string>(), Array.Empty<string>()));
        store.Setup(s => s.NewId()).Returns("my-2");
        var book = new LevelBook(Levels.All, store.Object);
        var before = Names(book.Playable);

        Assert.IsNull(book.Save(null, Named("New")));
        Assert.IsNull(book.Save("my-1", Named("Changed")));
        Assert.IsFalse(book.Remove("my-1"));
        Assert.IsFalse(book.Remove("trek-01"));
        Assert.IsFalse(book.RestoreOriginal("trek-02"));

        CollectionAssert.AreEqual(before, Names(book.Playable));
    }

    // ---- Progress ---------------------------------------------------------------------------

    private static Game NewGame(Progress progress, ILevelStore levels)
    {
        var store = new Mock<IProgressStore>();
        store.Setup(s => s.Load()).Returns(progress);
        return new Game(Levels.All, store.Object, new Mock<ISoundOut>().Object, levels);
    }

    private static Dictionary<string, (bool Open, int? Best)> Results(Game g) =>
        g.Book.Playable.ToDictionary(e => e.Name, e => (g.IsOpen(e), g.Best(e)));

    private static int IndexOf(Game g, string name) => g.Book.Playable.ToList().FindIndex(e => e.Name == name);

    private const string OldProgress = "unlocked=5\nsound=1\nmusic=0\nbest0=100\nbest1=80\nbest2=90\nbest3=100\n";

    [TestMethod]
    public void ProgressFileOfVersionOnePointOne_Loaded_EveryResultIsWithItsTrek()
    {
        var game = NewGame(Progress.Parse(OldProgress), new MemoryLevelStore());
        CollectionAssert.AreEqual(new int?[] { 100, 80, 90, 100, null }, game.Book.Playable.Take(5).Select(game.Best).ToArray());
        CollectionAssert.AreEqual(new[] { true, true, true, true, true, false }, game.Book.Playable.Take(6).Select(game.IsOpen).ToArray());
    }

    [TestMethod]
    public void OldProgress_LevelsAddedAndRemoved_OtherResultsDoNotMove()
    {
        var game = NewGame(Progress.Parse(OldProgress), new MemoryLevelStore());
        var before = Results(game);
        var own = game.Book.Save(null, Named("Own"));
        game.Book.Save(null, Named("Own Too"));
        game.Book.Remove("trek-02");
        game.Book.Remove(own!);

        var after = Results(game);
        Assert.IsFalse(after.ContainsKey("Straight Down"));
        foreach (var (name, result) in after)
            if (name != "Own Too") Assert.AreEqual(before[name], result, name);

        game.Book.BringBack("trek-02");
        Assert.AreEqual(before["Straight Down"], Results(game)["Straight Down"]);
    }

    [TestMethod]
    public void NewestTrekRemoved_NextOne_IsOpenUntilItComesBack()
    {
        var game = NewGame(Progress.Parse(OldProgress), new MemoryLevelStore());
        game.Book.Remove("trek-05");
        Assert.IsTrue(Results(game)["Up the Wall"].Open);
        Assert.IsFalse(Results(game)["Wrong Way"].Open);
        game.Book.BringBack("trek-05");
        Assert.IsFalse(Results(game)["Up the Wall"].Open);
    }

    private static void WinByWalking(Game game, string name)
    {
        game.StartLevel(IndexOf(game, name));
        game.KeyDown(GameKey.Enter);
        for (int i = 0; i < 6000 && game.Screen == Screen.Playing; i++) game.StepOnce();
        Assert.IsTrue(game.World!.Won, name);
    }

    [TestMethod]
    public void OwnLevelWon_ProgressWrittenAndRead_ResultIsWithThatLevelAndNoTrekOpens()
    {
        var levels = new MemoryLevelStore();
        var game = NewGame(new Progress(), levels);
        game.Book.Save(null, Named("Own"));
        game.Book.Save(null, Named("Own Too"));
        WinByWalking(game, "Own Too");

        var again = NewGame(Progress.Parse(game.Progress.Serialize()), levels);

        Assert.AreEqual((true, (int?)100), Results(again)["Own Too"]);
        Assert.AreEqual((true, (int?)null), Results(again)["Own"]);
        Assert.AreEqual(1, again.Progress.Unlocked);
    }

    [TestMethod]
    public void ChangedTrekWon_OriginalBroughtBack_OriginalKeepsItsOwnResultAndTheNextStaysOpen()
    {
        var game = NewGame(Progress.Parse(OldProgress), new MemoryLevelStore());
        game.Book.Save("trek-05", Named("Easy Five"));
        WinByWalking(game, "Easy Five");
        Assert.AreEqual(100, Results(game)["Easy Five"].Best);
        Assert.IsTrue(Results(game)["Up the Wall"].Open);

        game.Book.RestoreOriginal("trek-05");

        Assert.IsNull(Results(game)["Through the Hill"].Best);
        Assert.IsTrue(Results(game)["Up the Wall"].Open);
    }

    [TestMethod]
    public void UnfinishedVersionOfATrek_Listed_IsLeftOutAndDoesNotHoldUpTheNext()
    {
        var game = NewGame(Progress.Parse(OldProgress), new MemoryLevelStore());
        var broken = Named("No Door");
        broken.Exit = null;
        game.Book.Save("trek-05", broken);
        Assert.AreEqual(12, game.Book.Playable.Count);
        Assert.IsTrue(Results(game)["Up the Wall"].Open);
    }

    [TestMethod]
    public void LevelIdWithAnEqualsSign_ProgressWrittenAndRead_IsKept()
    {
        var p = new Progress();
        p.OwnBest["a=b"] = 70;
        Assert.AreEqual(70, Progress.Parse(p.Serialize()).OwnBest["A=B"]);
    }
}

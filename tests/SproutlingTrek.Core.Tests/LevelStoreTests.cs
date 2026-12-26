using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>Level files on disk.</summary>
[TestClass]
public class LevelStoreTests
{
    private string _folder = "";

    [TestInitialize]
    public void MakeFolder() => _folder = Directory.CreateTempSubdirectory("sproutling-test-").FullName;

    [TestCleanup]
    public void DropFolder() => Directory.Delete(_folder, recursive: true);

    private string FileOf(string id) => Path.Combine(_folder, "levels", id + ".txt");

    private static LevelData Named(string name)
    {
        var level = LevelData.Blank();
        level.Name = name;
        return level;
    }

    [TestMethod]
    public void NothingSavedYet_Loaded_IsEmpty()
    {
        var found = new FileLevelStore(Path.Combine(_folder, "not-there")).Load();
        Assert.AreEqual((0, 0, 0), (found.Levels.Count, found.Removed.Count, found.Unreadable.Count));
    }

    [TestMethod]
    public void LevelSaved_GameStartedAgain_LevelIsStillThere()
    {
        var level = LevelData.From(Levels.All[4]);
        Assert.IsTrue(new FileLevelStore(_folder).Save("my-1", level));
        var back = new FileLevelStore(_folder).Load().Levels["my-1"];
        Assert.AreEqual(LevelText.Write(level), LevelText.Write(back));
    }

    [TestMethod]
    public void LevelDeleted_GameStartedAgain_LevelIsGone()
    {
        var store = new FileLevelStore(_folder);
        store.Save("my-1", Named("A"));
        store.Save("my-2", Named("B"));
        Assert.IsTrue(store.Delete("my-1"));
        CollectionAssert.AreEqual(new[] { "my-2" }, new FileLevelStore(_folder).Load().Levels.Keys.ToArray());
    }

    [TestMethod]
    public void RemovedTreks_GameStartedAgain_AreRemembered()
    {
        new FileLevelStore(_folder).SaveRemoved(new HashSet<string> { "trek-03", "trek-07" });
        Assert.IsTrue(new FileLevelStore(_folder).Load().Removed.SetEquals(new[] { "trek-03", "trek-07" }));
    }

    [TestMethod]
    public void DamagedFilesAmongGoodOnes_Loaded_GoodOnesAreKeptAndTheOthersNamed()
    {
        new FileLevelStore(_folder).Save("my-1", Named("Good"));
        File.WriteAllText(FileOf("broken"), "SPROUTLING TREK LEVEL 1\nname=Half a lev");
        File.WriteAllBytes(FileOf("noise"), Enumerable.Range(0, 5000).Select(i => (byte)(i * 37)).ToArray());
        File.WriteAllText(FileOf("empty"), "");
        using (var big = File.Create(FileOf("huge"))) big.SetLength(3_000_000);

        var found = new FileLevelStore(_folder).Load();

        CollectionAssert.AreEqual(new[] { "my-1" }, found.Levels.Keys.ToArray());
        Assert.AreEqual(4, found.Unreadable.Count);
        StringAssert.Contains(found.Unreadable.Single(u => u.StartsWith("broken.txt")), "map is missing");
        StringAssert.Contains(found.Unreadable.Single(u => u.StartsWith("huge.txt")), "too big");
        Assert.IsTrue(File.Exists(FileOf("broken")));
    }

    [TestMethod]
    public void DamagedFile_LevelSavedOverIt_OldFileIsPutAside()
    {
        new FileLevelStore(_folder).Save("trek-02", Named("X"));
        File.WriteAllText(FileOf("trek-02"), "my precious typing mistake");
        var store = new FileLevelStore(_folder);
        store.Load();
        Assert.IsTrue(store.Save("trek-02", Named("New")));
        Assert.AreEqual("my precious typing mistake", File.ReadAllText(FileOf("trek-02") + ".unreadable"));
        Assert.AreEqual("New", new FileLevelStore(_folder).Load().Levels["trek-02"].Name);
    }

    [TestMethod]
    public void FolderCannotBeMade_LevelSaved_SaysItFailed()
    {
        File.WriteAllText(Path.Combine(_folder, "levels"), "a file where the folder should be");
        var store = new FileLevelStore(_folder);
        Assert.AreEqual(0, store.Load().Levels.Count);
        Assert.IsFalse(store.Save("my-1", Named("A")));
    }

    [TestMethod]
    public void SeveralNewIds_AskedForInARow_AreAllDifferentAndInOrder()
    {
        var store = new FileLevelStore(_folder);
        var ids = new List<string>();
        for (int i = 0; i < 20; i++)
        {
            ids.Add(store.NewId());
            store.Save(ids[^1], Named("A"));
        }
        CollectionAssert.AreEqual(ids.Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList(), ids);
    }
}

using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>Levels as text: what is written comes back the same, and damaged text is turned down with a reason.</summary>
[TestClass]
public class LevelTextTests
{
    private static LevelData ReadOk(string text)
    {
        var level = LevelText.Read(text, out var error);
        Assert.IsNotNull(level, error);
        return level;
    }

    private static string Reason(string text)
    {
        Assert.IsNull(LevelText.Read(text, out var error));
        return error;
    }

    private static string Changed(string line, string with)
    {
        var text = LevelText.Write(LevelData.Blank());
        StringAssert.Contains(text, line);
        return text.Replace(line, with);
    }

    [TestMethod]
    public void EveryBuiltInTrek_WrittenAndReadBack_IsExactlyTheSameLevel()
    {
        foreach (var trek in Levels.All)
        {
            var back = ReadOk(LevelText.Write(LevelData.From(trek))).ToLevelDef();
            Assert.AreEqual(trek.Name, back.Name);
            Assert.AreEqual(trek.Tip, back.Tip, trek.Name);
            Assert.AreEqual(trek.Theme, back.Theme);
            Assert.AreEqual((trek.Count, trek.Needed, trek.Pace, trek.TimeSeconds), (back.Count, back.Needed, back.Pace, back.TimeSeconds));
            Assert.AreEqual((trek.Entrance, trek.EntranceDir, trek.Exit), (back.Entrance, back.EntranceDir, back.Exit));
            foreach (var s in Skills.All) Assert.AreEqual(trek.SkillCounts.GetValueOrDefault(s), back.SkillCounts[s], $"{trek.Name} {s}");
            Assert.IsTrue(trek.CreateTerrain().SameAs(back.CreateTerrain().Snapshot()), trek.Name);
        }
    }

    [TestMethod]
    public void MapWithEveryMaterialInSinglePixels_WrittenAndReadBack_IsTheSame()
    {
        var level = LevelData.Blank();
        var rng = new Random(5);
        for (int y = 0; y < level.Map.Height; y++)
            for (int x = 0; x < level.Map.Width; x++) level.Map.Set(x, y, (Material)rng.Next(6));
        Assert.IsTrue(level.Map.SameAs(ReadOk(LevelText.Write(level)).Map.Snapshot()));
    }

    [TestMethod]
    public void UnfinishedLevel_WrittenAndReadBack_StaysUnfinished()
    {
        var level = LevelData.Blank();
        level.Entrance = null;
        level.Exit = null;
        level.Name = "";
        var back = ReadOk(LevelText.Write(level));
        Assert.IsNull(back.Entrance);
        Assert.IsNull(back.Exit);
        Assert.AreEqual("", back.Name);
        Assert.IsNotNull(back.Problem());
    }

    [TestMethod]
    public void NameWithAnEqualsSign_WrittenAndReadBack_IsKept()
    {
        var level = LevelData.Blank();
        level.Name = "1+1=2";
        Assert.AreEqual("1+1=2", ReadOk(LevelText.Write(level)).Name);
    }

    [TestMethod]
    public void TextWithUnixLineEndsAndBlankLines_Read_IsAccepted()
    {
        var text = LevelText.Write(LevelData.Blank()).Replace("\r\n", "\n\n");
        Assert.IsNull(ReadOk(text).Problem());
    }

    [TestMethod]
    public void NameTooLongOrWithLettersTheGameCannotDraw_Read_IsMadeToFit()
    {
        var level = ReadOk(Changed("name=My Level", "name=Caf\u00e9 at the far end of the long road"));
        Assert.AreEqual(LevelData.MaxName, level.Name.Length);
        StringAssert.StartsWith(level.Name, "Caf? at");
    }

    [DataTestMethod]
    [DataRow("SPROUTLING TREK LEVEL 1", "HELLO", "not a level file")]
    [DataRow("sproutlings=10", "sproutlings=100000", "sproutlings must be a number")]
    [DataRow("sproutlings=10", "sproutlings=ten", "sproutlings must be a number")]
    [DataRow("needed=7", "needed=0", "needed must be a number")]
    [DataRow("pace=50", "pace=-3", "pace must be a number")]
    [DataRow("seconds=240", "seconds=99999999999999", "seconds must be a number")]
    [DataRow("glide=2", "glide=100", "glide must be a number")]
    [DataRow("glide=2", "jump=2", "\"jump\" is not a setting")]
    [DataRow("glide=2", "glide", "can't read the line")]
    [DataRow("theme=meadow", "theme=7", "theme must be one of")]
    [DataRow("pod=60,120,right", "pod=60,120", "pod must look like")]
    [DataRow("pod=60,120,right", "pod=60,120,up", "pod must look like")]
    [DataRow("pod=60,120,right", "pod=480,120,left", "pod is outside the map")]
    [DataRow("door=420,159", "door=420,-1", "door is outside the map")]
    [DataRow("160*480.", "161*480.", "too many rows")]
    [DataRow("160*480.", "159*480.", "219 rows")]
    [DataRow("160*480.", "160*479.", "479 wide")]
    [DataRow("160*480.", "160*481.", "can't read map row 1")]
    [DataRow("160*480.", "160*480?", "can't read map row 1")]
    [DataRow("160*480.", "160*480", "can't read map row 1")]
    [DataRow("160*480.", "160*.", "can't read map row 1")]
    [DataRow("160*480.", "-1*480.", "can't read map row 1")]
    [DataRow("\r\nmap\r\n", "\r\n", "is not a setting|can't read the line|the map is missing")]
    public void DamagedText_Read_IsTurnedDownWithAReason(string line, string with, string reason)
    {
        var said = Reason(Changed(line, with));
        Assert.IsTrue(reason.Split('|').Any(said.Contains), said);
    }

    [TestMethod]
    public void EmptyText_Read_IsNotALevel() => StringAssert.Contains(Reason(""), "not a level file");

    [TestMethod]
    public void TextWithRandomDamage_Read_NeverThrows()
    {
        var good = LevelText.Write(LevelData.From(Levels.All[9]));
        var rng = new Random(99);
        for (int i = 0; i < 1500; i++)
        {
            var chars = good.ToCharArray().ToList();
            for (int k = rng.Next(1, 6); k > 0; k--)
            {
                int at = rng.Next(chars.Count);
                switch (rng.Next(3))
                {
                    case 0: chars[at] = (char)rng.Next(0, 300); break;
                    case 1: chars.RemoveRange(at, Math.Min(rng.Next(1, 200), chars.Count - at)); break;
                    default: chars.InsertRange(at, "=*#9,\n".Substring(rng.Next(6), 1)); break;
                }
                if (chars.Count == 0) chars.Add('x');
            }
            if (LevelText.Read(new string(chars.ToArray()), out var error) is { } level) _ = level.Problem();
            else Assert.IsTrue(error.Length > 0);
        }
    }
}

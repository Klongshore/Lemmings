using SproutlingTrek.Core;

namespace SproutlingTrek.Core.Tests;

/// <summary>Drawing a map, placing the pod and door, and undo.</summary>
[TestClass]
public class LevelEditorTests
{
    private static LevelEditor New() => new(LevelData.Blank(), null);

    private static void Stroke(LevelEditor e, bool erase, params (int X, int Y)[] path)
    {
        e.Press(path[0].X, path[0].Y, erase);
        foreach (var (x, y) in path.Skip(1)) e.Drag(x, y);
        e.Release();
    }

    [DataTestMethod]
    [DataRow(EditTool.Earth, Material.Earth)]
    [DataRow(EditTool.Stone, Material.Stone)]
    [DataRow(EditTool.Water, Material.Water)]
    [DataRow(EditTool.Thorns, Material.Thorns)]
    public void MaterialPicked_FastStrokeDrawn_LeavesNoGaps(EditTool tool, Material material)
    {
        var e = New();
        e.Pick(tool);
        for (int i = 0; i < 10; i++) e.ChangeSize(-1);
        Stroke(e, false, (100, 50), (300, 90));
        for (int x = 100; x <= 300; x++) Assert.AreEqual(material, e.Data.Map.Get(x, 50 + (x - 100) / 5), $"x {x}");
    }

    [TestMethod]
    public void AnyTool_RightButtonDragged_Erases()
    {
        foreach (var tool in Enum.GetValues<EditTool>())
        {
            var e = New();
            e.Pick(tool);
            Stroke(e, true, (200, 180), (220, 180));
            Assert.AreEqual(Material.Empty, e.Data.Map.Get(210, 180), tool.ToString());
        }
    }

    [TestMethod]
    public void BoxDraggedBackwardsPastTheEdge_Released_FillsUpToTheEdge()
    {
        var e = New();
        e.Pick(EditTool.Stone);
        e.Box = true;
        e.Press(20, 30, false);
        e.Drag(-50, -40);
        Assert.AreEqual(Material.Empty, e.Data.Map.Get(5, 5)); // only shown until the button is up
        e.Release();
        Assert.AreEqual(Material.Stone, e.Data.Map.Get(0, 0));
        Assert.AreEqual(Material.Stone, e.Data.Map.Get(20, 30));
        Assert.AreEqual(Material.Empty, e.Data.Map.Get(21, 30));
        Assert.IsNull(e.DragBox);
    }

    [TestMethod]
    public void DoorPlaced_AboveOrInsideTheGround_StandsOnTheGround()
    {
        var e = New();
        e.Pick(EditTool.Door);
        Stroke(e, false, (200, 60));
        Assert.AreEqual((200, 159), e.Data.Exit);
        Stroke(e, false, (300, 200));
        Assert.AreEqual((300, 159), e.Data.Exit);
        Assert.IsNull(e.Data.Problem());
    }

    [TestMethod]
    public void PodPlaced_AtTheVeryCorner_StaysInView()
    {
        var e = New();
        e.Pick(EditTool.Pod);
        Stroke(e, false, (479, 0));
        Assert.AreEqual((469, LevelEditor.PodTop), e.Data.Entrance);
    }

    [TestMethod]
    public void PodToolPickedTwice_Pod_TurnsRoundAndUndoTurnsItBack()
    {
        var e = New();
        e.Pick(EditTool.Pod);
        Assert.AreEqual(1, e.Data.EntranceDir);
        e.Pick(EditTool.Pod);
        Assert.AreEqual(-1, e.Data.EntranceDir);
        e.Undo();
        Assert.AreEqual(1, e.Data.EntranceDir);
    }

    [TestMethod]
    public void SeveralChanges_UndoneAndRedone_GoBackAndForthExactly()
    {
        var e = New();
        var states = new List<string> { LevelText.Write(e.Data) };
        void Did() => states.Add(LevelText.Write(e.Data));
        Stroke(e, false, (100, 100), (150, 120)); Did();
        e.Pick(EditTool.Door); Stroke(e, false, (300, 60)); Did();
        e.Pick(EditTool.Pod); Stroke(e, false, (90, 50)); Did();
        e.Pick(EditTool.Water); e.Box = true; Stroke(e, false, (10, 150), (40, 170)); Did();

        for (int i = states.Count - 2; i >= 0; i--)
        {
            Assert.IsTrue(e.Undo());
            Assert.AreEqual(states[i], LevelText.Write(e.Data));
        }
        Assert.IsFalse(e.Undo());
        for (int i = 1; i < states.Count; i++)
        {
            Assert.IsTrue(e.Redo());
            Assert.AreEqual(states[i], LevelText.Write(e.Data));
        }
        Assert.IsFalse(e.Redo());
    }

    [TestMethod]
    public void StrokeThatChangesNothing_Drawn_IsNotAnUndoStep()
    {
        var e = New();
        Stroke(e, false, (200, 190), (220, 190));
        Assert.IsFalse(e.CanUndo);
        Assert.IsFalse(e.HasUnsavedChanges);
    }

    [TestMethod]
    public void ChangeUndone_UnsavedChanges_AreNoneAgain()
    {
        var e = New();
        Stroke(e, false, (100, 100));
        Assert.IsTrue(e.HasUnsavedChanges);
        e.Undo();
        Assert.IsFalse(e.HasUnsavedChanges);
    }
}

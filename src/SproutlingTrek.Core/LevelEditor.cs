namespace SproutlingTrek.Core;

public enum EditTool
{
    Earth,
    Stone,
    Water,
    Thorns,
    Erase,
    Pod,
    Door,
}

/// <summary>Editing one level's map: drawing, placing the seed pod and the door, undo and redo.</summary>
public sealed class LevelEditor
{
    private static readonly int[] Radii = { 1, 2, 3, 4, 6, 8, 11, 15, 20, 28 };
    private const int MaxUndo = 60;
    /// <summary>The pod hangs a little above its drop point, so it needs some room under the top edge.</summary>
    public const int PodTop = 16;
    public const int DoorTop = 16;

    private sealed record MapState(Material[] Cells, (int X, int Y)? Entrance, int Dir, (int X, int Y)? Exit);

    private readonly List<MapState> _undo = new();
    private readonly List<MapState> _redo = new();
    private string _savedText;
    private MapState? _before;
    private bool _erasing;
    private int _lastX, _lastY;
    private int _sizeIndex = 4;

    /// <param name="id">The level's id, or null for a level that has never been saved.</param>
    public LevelEditor(LevelData data, string? id)
    {
        Data = data;
        Id = id;
        _savedText = LevelText.Write(data);
    }

    public LevelData Data { get; }
    public string? Id { get; private set; }
    public EditTool Tool { get; private set; } = EditTool.Earth;
    /// <summary>Drag out boxes instead of painting with the brush.</summary>
    public bool Box { get; set; }
    public int Radius => Radii[_sizeIndex];
    /// <summary>Brush size as shown to the player, from 1.</summary>
    public int Size => _sizeIndex + 1;
    public bool IsDrawing => _before is not null;
    public bool CanUndo => _undo.Count > 0;
    public bool CanRedo => _redo.Count > 0;
    public bool HasUnsavedChanges => LevelText.Write(Data) != _savedText;
    public bool IsPlacing => Tool is EditTool.Pod or EditTool.Door;

    /// <summary>The box being dragged out, or null.</summary>
    public (int X, int Y, int W, int H)? DragBox { get; private set; }
    private int _boxX, _boxY;

    public void Saved(string id)
    {
        Id = id;
        _savedText = LevelText.Write(Data);
    }

    /// <summary>Picks a tool. Picking the seed pod again turns it round.</summary>
    public void Pick(EditTool tool)
    {
        if (tool == EditTool.Pod && Tool == EditTool.Pod) TurnPod();
        Tool = tool;
    }

    private void TurnPod()
    {
        Remember(Capture());
        Data.EntranceDir = -Data.EntranceDir;
    }

    public void ChangeSize(int delta) => _sizeIndex = Math.Clamp(_sizeIndex + delta, 0, Radii.Length - 1);

    // ---- Drawing with the mouse --------------------------------------------------------

    /// <summary>The button goes down on the map. With <paramref name="erase"/> the brush or box rubs out.</summary>
    public void Press(int x, int y, bool erase)
    {
        if (IsDrawing) return;
        _before = Capture();
        _erasing = erase || Tool == EditTool.Erase;
        (_lastX, _lastY) = (_boxX, _boxY) = (x, y);
        if (IsPlacing && !erase) Place(x, y);
        else if (Box) DragBox = BoxTo(x, y);
        else Paint(x, y);
    }

    public void Drag(int x, int y)
    {
        if (!IsDrawing) return;
        if (IsPlacing && !_erasing) Place(x, y);
        else if (Box) DragBox = BoxTo(x, y);
        else
        {
            // fill in between two mouse positions, however fast it moves
            int steps = Math.Max(1, Math.Max(Math.Abs(x - _lastX), Math.Abs(y - _lastY)));
            int stride = Math.Max(1, Radius / 3);
            int fromX = _lastX, fromY = _lastY;
            for (int i = stride; i < steps; i += stride) Paint(fromX + (x - fromX) * i / steps, fromY + (y - fromY) * i / steps);
            Paint(x, y);
        }
        (_lastX, _lastY) = (x, y);
    }

    public void Release()
    {
        if (_before is not { } before) return;
        if (DragBox is { } b) Data.Map.FillRect(b.X, b.Y, b.W, b.H, Ink);
        DragBox = null;
        _before = null;
        if (!Data.Map.SameAs(before.Cells) || Data.Entrance != before.Entrance || Data.Exit != before.Exit) Remember(before);
    }

    private Material Ink => _erasing ? Material.Empty : Tool switch
    {
        EditTool.Earth => Material.Earth,
        EditTool.Stone => Material.Stone,
        EditTool.Water => Material.Water,
        EditTool.Thorns => Material.Thorns,
        _ => Material.Empty,
    };

    private void Paint(int x, int y) => Data.Map.FillEllipse(x, y, Radius, Radius, Ink);

    private (int X, int Y, int W, int H) BoxTo(int x, int y)
    {
        x = Math.Clamp(x, 0, World.PlayWidth - 1);
        y = Math.Clamp(y, 0, World.PlayHeight - 1);
        return (Math.Min(x, _boxX), Math.Min(y, _boxY), Math.Abs(x - _boxX) + 1, Math.Abs(y - _boxY) + 1);
    }

    private void Place(int x, int y)
    {
        if (Tool == EditTool.Pod) Data.Entrance = PodAt(x, y);
        else Data.Exit = DoorAt(x, y);
    }

    /// <summary>Where the pod goes for a mouse position.</summary>
    public static (int X, int Y) PodAt(int x, int y) =>
        (Math.Clamp(x, 10, World.PlayWidth - 11), Math.Clamp(y, PodTop, World.PlayHeight - 2));

    /// <summary>Where the door goes for a mouse position: down on the ground, or up out of it.</summary>
    public (int X, int Y) DoorAt(int x, int y)
    {
        x = Math.Clamp(x, 16, World.PlayWidth - 17);
        y = Math.Clamp(y, DoorTop, World.PlayHeight - 2);
        var map = Data.Map;
        int feet = y;
        while (feet > DoorTop && map.IsSolid(x, feet)) feet--;
        while (feet < World.PlayHeight - 2 && !map.IsSolid(x, feet + 1)) feet++;
        return (x, map.IsSolid(x, feet + 1) ? feet : y);
    }

    // ---- Undo --------------------------------------------------------------------------

    private MapState Capture() => new(Data.Map.Snapshot(), Data.Entrance, Data.EntranceDir, Data.Exit);

    private void Remember(MapState state)
    {
        _undo.Add(state);
        if (_undo.Count > MaxUndo) _undo.RemoveAt(0);
        _redo.Clear();
    }

    public bool Undo() => Swap(_undo, _redo);

    public bool Redo() => Swap(_redo, _undo);

    private bool Swap(List<MapState> from, List<MapState> to)
    {
        if (IsDrawing || from.Count == 0) return false;
        to.Add(Capture());
        var state = from[^1];
        from.RemoveAt(from.Count - 1);
        Data.Map.Restore(state.Cells);
        Data.Entrance = state.Entrance;
        Data.EntranceDir = state.Dir;
        Data.Exit = state.Exit;
        return true;
    }
}

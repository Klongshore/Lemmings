using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core;

/// <summary>The part of the game for adding, changing and removing levels.</summary>
public sealed partial class Game
{
    private LevelEditor? _editor;
    private WorldRenderer? _mapRenderer;
    private Theme _mapTheme;
    private bool _testing;
    private string? _chosenId;
    private bool _unreadableShown;

    /// <summary>The level open in the editor, also during a test play.</summary>
    public LevelEditor? Editor => _editor;
    /// <summary>A test play from the editor is running. Its result doesn't count.</summary>
    public bool Testing => _testing;
    /// <summary>The level picked in the list for changing levels.</summary>
    public LevelEntry? Chosen => _book.Find(_chosenId);
    /// <summary>A question or message box is showing.</summary>
    public bool IsAsking => _dialog is not null;
    /// <summary>Escape has something to close in the game, so it shouldn't leave full screen.</summary>
    public bool KeepsEscape => AskingToFinish || IsAsking || IsTyping;

    // ---- Questions and messages ----------------------------------------------------------

    /// <summary>The last button is what Escape does. Enter does nothing when a wrong press would lose something.</summary>
    private sealed record Dialog(string Title, string Text, bool Careful, (string Label, Action? Do)[] Buttons)
    {
        public List<string> Lines { get; } = Text.Split('\n').SelectMany(l => PixelFont.Wrap(l, DialogWidth - 30)).ToList();
        public int Height => 62 + Lines.Count * 11;
    }

    private const int DialogWidth = 370;
    private Dialog? _dialog;

    private void Ask(string title, string text, bool careful, params (string, Action?)[] buttons)
    {
        LetGo();
        _toastUntilFrame = 0;
        _dialog = new Dialog(title, text, careful, buttons);
    }

    private void Tell(string title, string text) => Ask(title, text, false, ("OK", null));

    private static Box DialogButton(Dialog d, int i)
    {
        const int w = 108, gap = 10;
        int total = d.Buttons.Length * (w + gap) - gap;
        return new Box((ScreenWidth - total) / 2 + i * (w + gap), DialogTop(d) + d.Height - 28, w, 20);
    }

    private static int DialogTop(Dialog d) => (ScreenHeight - d.Height) / 2 - 10;

    private void ClickDialog(int x, int y)
    {
        for (int i = 0; i < _dialog!.Buttons.Length; i++)
            if (HitButton(DialogButton(_dialog, i), x, y))
            {
                Answer(i);
                return;
            }
    }

    private void KeyInDialog(GameKey key)
    {
        if (key == GameKey.Escape) Answer(_dialog!.Buttons.Length - 1);
        else if (key == GameKey.Enter && !_dialog!.Careful) Answer(0);
    }

    private void Answer(int button)
    {
        var act = _dialog!.Buttons[button].Do;
        _dialog = null;
        _sound.Play(SoundId.Click);
        act?.Invoke();
    }

    private void DrawDialog(Canvas c, Dialog d)
    {
        int x = (ScreenWidth - DialogWidth) / 2, y = DialogTop(d);
        c.BlendRect(0, 0, ScreenWidth, ScreenHeight, ShadowInk, 0.45);
        c.BlendRect(x, y, DialogWidth, d.Height, ShadowInk, 0.94);
        c.Rect(x, y, DialogWidth, d.Height, d.Careful ? Bad : Warm);
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 9, d.Title, Ink, 2);
        for (int i = 0; i < d.Lines.Count; i++) PixelFont.DrawCentered(c, ScreenWidth / 2, y + 30 + i * 11, d.Lines[i], Ink);
        for (int i = 0; i < d.Buttons.Length; i++) DrawButton(c, DialogButton(d, i), d.Buttons[i].Label);
    }

    // ---- The list ------------------------------------------------------------------------

    private static readonly Box ShopBack = new(8, 246, 46, 18);
    private static readonly Box ShopNew = new(62, 246, 66, 18);
    private static readonly Box ShopEdit = new(132, 246, 40, 18);
    private static readonly Box ShopCopy = new(176, 246, 40, 18);
    private static readonly Box ShopRemove = new(220, 246, 70, 18);
    private static readonly Box ShopOriginal = new(294, 246, 62, 18);
    private static readonly PageArrows ShopPages = new(new Box(390, 246, 22, 18), new Box(450, 246, 22, 18));

    public void OpenWorkshop()
    {
        Screen = Screen.Workshop;
        TurnPage(0);
        if (_unreadableShown || _book.Unreadable.Count == 0) return;
        _unreadableShown = true;
        int n = _book.Unreadable.Count;
        var text = string.Join('\n', _book.Unreadable.Take(4));
        if (n > 4) text += $"\nAND {n - 4} MORE";
        Tell(n == 1 ? "ONE LEVEL FILE LEFT OUT" : n + " LEVEL FILES LEFT OUT", text + "\nNOTHING WAS DELETED.");
    }

    private void Choose(string? id)
    {
        _chosenId = id;
        for (int i = 0; i < _book.All.Count; i++)
            if (_book.All[i].Id == id) _page = i / CardsPerPage;
    }

    private void ClickWorkshop(int x, int y, bool right)
    {
        if (right || HitButton(ShopBack, x, y)) { LeaveWorkshop(); return; }
        if (ClickPages(ShopPages, _book.All.Count, x, y)) return;
        foreach (int i in OnPage(_book.All.Count))
        {
            if (!HitButton(LevelCard(i % CardsPerPage), x, y)) continue;
            _chosenId = _book.All[i].Id;
            _toastUntilFrame = 0;
            _sound.Play(SoundId.Click);
            return;
        }
        if (HitButton(ShopNew, x, y)) { _sound.Play(SoundId.Click); OpenEditor(LevelData.Blank(), null); return; }
        if (Chosen is not { } chosen) return;
        if (HitButton(ShopEdit, x, y)) EditChosen();
        else if (HitButton(ShopCopy, x, y)) CopyLevel(chosen);
        else if (HitButton(ShopRemove, x, y)) RemoveOrBringBack(chosen);
        else if (HitButton(ShopOriginal, x, y) && chosen.IsChanged) AskForOriginal(chosen);
    }

    private void KeyInWorkshop(GameKey key)
    {
        if (key == GameKey.Escape) LeaveWorkshop();
        else if (key == GameKey.Enter) EditChosen();
        else if (key == GameKey.NextSkill) TurnPage(+1);
        else if (key == GameKey.PrevSkill) TurnPage(-1);
    }

    private void LeaveWorkshop()
    {
        Screen = Screen.LevelSelect;
        TurnPage(0);
        _sound.Play(SoundId.Click);
    }

    private void EditChosen()
    {
        if (Chosen is not { IsRemoved: false } chosen) return;
        _sound.Play(SoundId.Click);
        OpenEditor(chosen.ToData(), chosen.Id);
    }

    private void CopyLevel(LevelEntry from)
    {
        var copy = from.ToData();
        if (!copy.Name.StartsWith("Copy of ", StringComparison.Ordinal)) copy.Name = LevelText.CleanText("Copy of " + copy.Name, LevelData.MaxName);
        if (_book.Save(null, copy) is not { } id) { TellNotSaved(); return; }
        Choose(id);
        _sound.Play(SoundId.Assign);
        ShowToast("COPIED TO YOUR LEVELS AS " + Label(Chosen!));
    }

    private void RemoveOrBringBack(LevelEntry level)
    {
        if (level.IsRemoved)
        {
            if (!_book.BringBack(level.Id)) { TellNotSaved(); return; }
            _sound.Play(SoundId.Assign);
            ShowToast("TREK " + Label(level) + " IS BACK");
            return;
        }
        _sound.Play(SoundId.Click);
        if (level.IsOwn)
            Ask("REMOVE THIS LEVEL?", $"'{level.Name}' IS YOUR OWN LEVEL. IT WILL BE GONE FOR GOOD.", true,
                ("REMOVE", () => Remove(level)), ("KEEP IT", null));
        else
            Ask("REMOVE THIS TREK?", $"'{level.Name}' LEAVES THE LIST OF LEVELS. YOU CAN BRING IT BACK HERE ANY TIME.", true,
                ("REMOVE", () => Remove(level)), ("KEEP IT", null));
    }

    private void Remove(LevelEntry level)
    {
        if (!_book.Remove(level.Id)) { TellNotSaved(); return; }
        if (level.IsOwn)
        {
            _chosenId = null;
            ForgetBest(level.Id);
            TurnPage(0);
        }
        _sound.Play(SoundId.Puff);
        ShowToast(level.IsOwn ? "LEVEL REMOVED" : "TREK REMOVED. BRING BACK UNDOES IT");
    }

    private void AskForOriginal(LevelEntry trek)
    {
        _sound.Play(SoundId.Click);
        Ask("BACK TO THE ORIGINAL?", $"YOUR CHANGES TO TREK {Label(trek)} WILL BE GONE FOR GOOD.", true, ("USE ORIGINAL", () =>
        {
            if (!_book.RestoreOriginal(trek.Id)) { TellNotSaved(); return; }
            ForgetBest(trek.Id);
            _sound.Play(SoundId.Assign);
            ShowToast("TREK " + Label(trek) + " IS THE ORIGINAL AGAIN");
        }), ("KEEP MINE", null));
    }

    private void ForgetBest(string id)
    {
        if (_progress.OwnBest.Remove(id)) _store.Save(_progress);
    }

    private void TellNotSaved()
    {
        _sound.Play(SoundId.Denied);
        Tell("THAT DIDN'T WORK", "WINDOWS WOULDN'T LET THE GAME CHANGE ITS LEVEL FILES. IS THE DISK FULL?");
    }

    private void DrawWorkshop(Canvas c)
    {
        DrawMenuBackdrop(c, Theme.Meadow);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 10, "EDIT LEVELS", Ink, 2, ShadowInk);
        var chosen = Chosen;
        if (Frame >= _toastUntilFrame)
            PixelFont.DrawCentered(c, ScreenWidth / 2, 30, chosen is null ? "CLICK A LEVEL TO CHANGE, COPY OR REMOVE IT, OR MAKE A NEW ONE."
                : chosen.IsRemoved ? "THIS TREK IS OFF THE LIST. BRING BACK PUTS IT ON AGAIN."
                : chosen.Problem is { } problem ? "NOT READY TO PLAY: " + problem
                : chosen.IsChanged ? "YOU CHANGED THIS TREK. ORIGINAL BRINGS THE FIRST VERSION BACK."
                : chosen.IsOwn ? "ONE OF YOUR OWN LEVELS." : "A BUILT-IN TREK. THE ORIGINAL IS KEPT WHEN YOU CHANGE IT.", Warm, 1, ShadowInk);
        foreach (int i in OnPage(_book.All.Count))
        {
            var e = _book.All[i];
            var (status, color) = e.IsRemoved ? ("REMOVED", Bad)
                : e.Problem is not null ? ("UNFINISHED", Bad)
                : e.IsChanged ? ("CHANGED", Accent)
                : e.IsOwn ? ("YOUR LEVEL", Accent) : ("BUILT-IN", InkDim);
            DrawLevelCard(c, i, e, true, e.Id == _chosenId, status, color);
        }
        DrawButton(c, ShopBack, "BACK");
        DrawButton(c, ShopNew, "NEW LEVEL");
        DrawButton(c, ShopEdit, "EDIT", chosen is { IsRemoved: false });
        DrawButton(c, ShopCopy, "COPY", chosen is not null);
        DrawButton(c, ShopRemove, chosen is { IsRemoved: true } ? "BRING BACK" : "REMOVE", chosen is not null);
        DrawButton(c, ShopOriginal, "ORIGINAL", chosen is { IsChanged: true });
        DrawPages(c, ShopPages, _book.All.Count);
    }

    // ---- The map editor --------------------------------------------------------------------

    private enum EditorButton
    {
        Earth, Stone, Water, Thorns, Erase, Brush, Box, Smaller, Bigger, Help,
        Pod, Door, Undo, Redo, Setup, Test, Save, Exit,
    }

    private static readonly (EditorButton Id, Box Box)[] EditorButtons =
    {
        (EditorButton.Earth, new(4, 233, 50, 17)),
        (EditorButton.Stone, new(56, 233, 50, 17)),
        (EditorButton.Water, new(108, 233, 50, 17)),
        (EditorButton.Thorns, new(160, 233, 54, 17)),
        (EditorButton.Erase, new(216, 233, 50, 17)),
        (EditorButton.Brush, new(280, 233, 42, 17)),
        (EditorButton.Box, new(324, 233, 32, 17)),
        (EditorButton.Smaller, new(366, 233, 18, 17)),
        (EditorButton.Bigger, new(406, 233, 18, 17)),
        (EditorButton.Help, new(436, 233, 40, 17)),
        (EditorButton.Pod, new(4, 251, 50, 17)),
        (EditorButton.Door, new(56, 251, 50, 17)),
        (EditorButton.Undo, new(120, 251, 44, 17)),
        (EditorButton.Redo, new(166, 251, 44, 17)),
        (EditorButton.Setup, new(224, 251, 98, 17)),
        (EditorButton.Test, new(324, 251, 48, 17)),
        (EditorButton.Save, new(374, 251, 50, 17)),
        (EditorButton.Exit, new(436, 251, 40, 17)),
    };

    private static EditorButton? EditorButtonAt(int x, int y)
    {
        foreach (var (id, box) in EditorButtons)
            if (HitButton(box, x, y)) return id;
        return null;
    }

    private void OpenEditor(LevelData data, string? id)
    {
        _editor = new LevelEditor(data, id);
        _mapRenderer = null;
        _toastUntilFrame = 0;
        Screen = Screen.Editor;
    }

    private void ClickEditor(int x, int y, bool right)
    {
        var ed = _editor!;
        if (x < 0 || x >= ScreenWidth || y < 0) return;
        if (y < PanelTop) ed.Press(x, y, right);
        else if (!right && EditorButtonAt(x, y) is { } b) PressEditorButton(b);
    }

    private void PressEditorButton(EditorButton b)
    {
        var ed = _editor!;
        _sound.Play(SoundId.Click);
        switch (b)
        {
            case EditorButton.Earth: ed.Pick(EditTool.Earth); break;
            case EditorButton.Stone: ed.Pick(EditTool.Stone); break;
            case EditorButton.Water: ed.Pick(EditTool.Water); break;
            case EditorButton.Thorns: ed.Pick(EditTool.Thorns); break;
            case EditorButton.Erase: ed.Pick(EditTool.Erase); break;
            case EditorButton.Pod: ed.Pick(EditTool.Pod); break;
            case EditorButton.Door: ed.Pick(EditTool.Door); break;
            case EditorButton.Brush: ed.Box = false; break;
            case EditorButton.Box: ed.Box = true; break;
            case EditorButton.Smaller: ed.ChangeSize(-1); break;
            case EditorButton.Bigger: ed.ChangeSize(+1); break;
            case EditorButton.Undo: ed.Undo(); break;
            case EditorButton.Redo: ed.Redo(); break;
            case EditorButton.Help: Screen = Screen.EditorHelp; break;
            case EditorButton.Setup: Screen = Screen.Setup; break;
            case EditorButton.Test: StartTest(); break;
            case EditorButton.Save: SaveLevel(null); break;
            case EditorButton.Exit: CloseEditor(ToWorkshop); break;
        }
    }

    private void KeyInEditor(GameKey key)
    {
        if (_editor!.IsDrawing) return;
        EditorButton? b = key switch
        {
            GameKey.Skill1 => EditorButton.Earth,
            GameKey.Skill2 => EditorButton.Stone,
            GameKey.Skill3 => EditorButton.Water,
            GameKey.Skill4 => EditorButton.Thorns,
            GameKey.Skill5 => EditorButton.Erase,
            GameKey.Skill6 => EditorButton.Pod,
            GameKey.Skill7 => EditorButton.Door,
            GameKey.PaceUp => EditorButton.Bigger,
            GameKey.PaceDown => EditorButton.Smaller,
            GameKey.Undo => EditorButton.Undo,
            GameKey.Redo => EditorButton.Redo,
            GameKey.Save => EditorButton.Save,
            GameKey.Help => EditorButton.Help,
            GameKey.Escape => EditorButton.Exit,
            _ => null,
        };
        if (b is { } button) PressEditorButton(button);
    }

    /// <summary>Plays the level as it stands now. Nothing is saved and no result is kept.</summary>
    private void StartTest()
    {
        if (_editor!.Data.Problem() is { } problem)
        {
            Tell("NOT READY TO PLAY YET", problem);
            return;
        }
        _testing = true;
        Begin(_editor.Data.ToLevelDef());
        BeginPlay();
    }

    private void SaveLevel(Action? then)
    {
        if (_editor!.Data.Problem() is { } problem)
            Ask("NOT READY TO PLAY YET", problem + "\nYOU CAN SAVE IT AS UNFINISHED AND CARRY ON LATER.", false,
                ("SAVE ANYWAY", () => SaveNow(then)), ("KEEP EDITING", null));
        else SaveNow(then);
    }

    private void SaveNow(Action? then)
    {
        var ed = _editor!;
        var before = _book.Find(ed.Id);
        bool playsTheSame = before is not null && LevelText.PlayPart(before.ToData()) == LevelText.PlayPart(ed.Data);
        if (_book.Save(ed.Id, ed.Data) is not { } id)
        {
            TellNotSaved();
            return;
        }
        if (!playsTheSame) ForgetBest(id); // the old result was for another level
        ed.Saved(id);
        Choose(id);
        var now = _book.Find(id)!;
        _sound.Play(SoundId.Saved);
        ShowToast(now.Problem is not null ? "SAVED AS UNFINISHED"
            : now.IsOwn ? "SAVED AS LEVEL " + Label(now)
            : now.IsChanged ? "SAVED. THE ORIGINAL TREK IS KEPT TOO" : "SAVED. THIS IS THE ORIGINAL TREK");
        then?.Invoke();
    }

    /// <summary>Leaves the editor, asking first if something would be lost.</summary>
    private void CloseEditor(Action then)
    {
        if (!_editor!.HasUnsavedChanges) then();
        else
            Ask("SAVE YOUR CHANGES?", $"'{_editor.Data.Name}' HAS CHANGES THAT ARE NOT SAVED.", true,
                ("SAVE", () => SaveLevel(then)), ("DON'T SAVE", then), ("KEEP EDITING", null));
    }

    private void ToWorkshop()
    {
        _editor = null;
        OpenWorkshop();
    }

    /// <summary>
    /// The player wants to close the window. Returns false if there are unsaved changes: the game then
    /// asks what to do, and sets <see cref="WantsQuit"/> once it may close.
    /// </summary>
    public bool RequestClose()
    {
        if (WantsQuit || _editor is null) return true;
        LetGo();
        StopTyping();
        if (!_editor.HasUnsavedChanges) return true;
        if (Screen is not (Screen.Editor or Screen.Setup)) Screen = Screen.Editor;
        _testing = false;
        AskingToFinish = false;
        CloseEditor(() => WantsQuit = true);
        return false;
    }

    private WorldRenderer MapRenderer()
    {
        var data = _editor!.Data;
        if (_mapRenderer is null || _mapTheme != data.Theme)
        {
            _mapRenderer = new WorldRenderer(data.Theme, data.Map);
            _mapTheme = data.Theme;
        }
        return _mapRenderer;
    }

    private void DrawEditor(Canvas c)
    {
        var ed = _editor!;
        var data = ed.Data;
        MapRenderer().DrawMap(c, Frame);
        if (data.Exit is { } door) Sprites.DrawExit(c, door.X, door.Y, Frame, data.Theme);
        if (data.Entrance is { } pod)
        {
            DrawDrop(c, pod);
            Sprites.DrawEntrance(c, pod.X, pod.Y, 0);
            // which way they set off
            for (int k = 0; k < 5; k++) c.FillRect(pod.X + data.EntranceDir * (13 + k), pod.Y - 8 - (4 - k), 1, 2 * (4 - k) + 1, Accent);
        }
        if (_dialog is null && _mouseY >= 0 && _mouseY < PanelTop) DrawEditorMark(c);
        DrawEditorPanel(c);
    }

    /// <summary>A dotted line down to where they land: red if nobody lives through it without a leaf.</summary>
    private void DrawDrop(Canvas c, (int X, int Y) pod)
    {
        var map = _editor!.Data.Map;
        int y = pod.Y;
        while (y + 1 < map.Height && !map.IsSolid(pod.X, y + 1) && !map.IsDeadly(pod.X, y)) y++;
        bool safe = map.IsSolid(pod.X, y + 1) && !map.IsDeadly(pod.X, y) && y - pod.Y <= World.SplatDistance;
        for (int yy = pod.Y + 2; yy <= y; yy++)
            if (yy % 4 < 2) c.Set(pod.X, yy, safe ? Accent : Bad);
    }

    /// <summary>Shows what a click would do: the brush, the box, or where the pod or door would go.</summary>
    private void DrawEditorMark(Canvas c)
    {
        var ed = _editor!;
        void Frame(int x, int y, int w, int h) => c.Rect(x, y, w, h, Ink);
        if (ed.DragBox is { } b) Frame(b.X, b.Y, b.W, b.H);
        else if (ed.Tool == EditTool.Pod)
        {
            var (x, y) = LevelEditor.PodAt(_mouseX, _mouseY);
            Frame(x - 10, y - 15, 21, 14);
        }
        else if (ed.Tool == EditTool.Door)
        {
            var (x, y) = ed.DoorAt(_mouseX, _mouseY);
            Frame(x - 16, y - 16, 33, 18);
        }
        else if (!ed.Box)
        {
            int r = ed.Radius, dots = 12 + r * 6;
            for (int i = 0; i < dots; i++)
                c.Blend((int)Math.Round(_mouseX + (r + 1) * Math.Cos(i * 2 * Math.PI / dots)),
                    (int)Math.Round(_mouseY + (r + 1) * Math.Sin(i * 2 * Math.PI / dots)), Ink, 0.8);
        }
    }

    private void DrawEditorPanel(Canvas c)
    {
        var ed = _editor!;
        c.FillRect(0, PanelTop, ScreenWidth, ScreenHeight - PanelTop, PanelBg);
        c.FillRect(0, PanelTop, ScreenWidth, 1, PanelEdge);
        var over = _dialog is null ? EditorButtonAt(_mouseX, _mouseY) : null;
        var problem = ed.Data.Problem();
        string line = over is { } o ? Hint(o) : problem is not null ? "NOT READY YET: " + problem : ToolHint();
        PixelFont.Draw(c, 5, PanelTop + 4, line, over is null && problem is not null ? Bad : Ink);
        var palette = WorldRenderer.PaletteFor(ed.Data.Theme);
        foreach (var (id, box) in EditorButtons)
        {
            bool on = id switch
            {
                EditorButton.Earth => ed.Tool == EditTool.Earth,
                EditorButton.Stone => ed.Tool == EditTool.Stone,
                EditorButton.Water => ed.Tool == EditTool.Water,
                EditorButton.Thorns => ed.Tool == EditTool.Thorns,
                EditorButton.Erase => ed.Tool == EditTool.Erase,
                EditorButton.Pod => ed.Tool == EditTool.Pod,
                EditorButton.Door => ed.Tool == EditTool.Door,
                EditorButton.Brush => !ed.IsPlacing && !ed.Box,
                EditorButton.Box => !ed.IsPlacing && ed.Box,
                _ => false,
            };
            bool enabled = id switch
            {
                EditorButton.Undo => ed.CanUndo,
                EditorButton.Redo => ed.CanRedo,
                _ => true,
            };
            string label = id switch
            {
                EditorButton.Smaller => "-",
                EditorButton.Bigger => "+",
                EditorButton.Pod => ed.Data.EntranceDir > 0 ? "POD >" : "< POD",
                EditorButton.Setup => "SETTINGS",
                _ => id.ToString().ToUpperInvariant(),
            };
            int? swatch = id switch
            {
                EditorButton.Earth => palette.Earth,
                EditorButton.Stone => palette.Stone,
                EditorButton.Water => palette.Water,
                EditorButton.Thorns => palette.Thorns,
                _ => null,
            };
            bool hover = over == id && enabled;
            c.FillRect(box.X, box.Y, box.W, box.H, on || hover ? ButtonHi : ButtonBg);
            c.Rect(box.X, box.Y, box.W, box.H, on ? Accent : hover ? InkDim : PanelEdge);
            int centre = box.X + box.W / 2;
            if (swatch is { } s)
            {
                c.FillRect(box.X + 4, box.Y + 5, 6, 7, s);
                centre += 5;
            }
            PixelFont.DrawCentered(c, centre, box.Y + 5, label, enabled ? Ink : InkDim);
        }
        PixelFont.DrawCentered(c, 395, 238, ed.Size.ToString(), Warm);
    }

    private string ToolHint()
    {
        var ed = _editor!;
        return ed.Tool switch
        {
            EditTool.Pod => "CLICK TO HANG THE SEED POD. PICK POD AGAIN TO TURN IT ROUND.",
            EditTool.Door => "CLICK TO SET THE HOME DOOR. IT DROPS ONTO THE GROUND BELOW.",
            _ when ed.Box => "DRAG OUT A BOX. DRAG WITH THE RIGHT BUTTON TO ERASE ONE.",
            _ => "HOLD AND DRAG TO DRAW. RIGHT BUTTON ERASES. WHEEL CHANGES THE SIZE.",
        };
    }

    private static string Hint(EditorButton b) => b switch
    {
        EditorButton.Earth => "EARTH: SPROUTLINGS WALK ON IT AND CAN DIG IT. (1)",
        EditorButton.Stone => "STONE: SPROUTLINGS WALK ON IT BUT CAN'T DIG IT. (2)",
        EditorButton.Water => "WATER: DEADLY. (3)",
        EditorButton.Thorns => "THORNS: DEADLY. (4)",
        EditorButton.Erase => "RUB OUT. THE RIGHT MOUSE BUTTON DOES IT TOO. (5)",
        EditorButton.Brush => "PAINT WITH A ROUND BRUSH.",
        EditorButton.Box => "DRAG OUT BOXES.",
        EditorButton.Smaller => "A SMALLER BRUSH. (- OR MOUSE WHEEL)",
        EditorButton.Bigger => "A BIGGER BRUSH. (+ OR MOUSE WHEEL)",
        EditorButton.Help => "HOW TO MAKE A LEVEL. (H)",
        EditorButton.Pod => "THE SEED POD THEY DROP FROM. PICK IT AGAIN TO TURN IT ROUND. (6)",
        EditorButton.Door => "THE DOOR THEY HAVE TO REACH. (7)",
        EditorButton.Undo => "TAKE BACK THE LAST CHANGE TO THE MAP. (CTRL+Z)",
        EditorButton.Redo => "DO IT AGAIN AFTER ALL. (CTRL+Y)",
        EditorButton.Setup => "SET THE NAME, TIP, LOOK, NUMBERS, TIME AND JOBS.",
        EditorButton.Test => "PLAY IT NOW TO SEE IF IT WORKS. NOTHING IS SAVED BY IT.",
        EditorButton.Save => "SAVE THE LEVEL. (CTRL+S)",
        EditorButton.Exit => "BACK TO THE LIST. IT ASKS IF SOMETHING ISN'T SAVED. (ESC)",
        _ => "",
    };

    private void DrawEditorHelp(Canvas c)
    {
        DrawMenuBackdrop(c, Theme.Cavern);
        c.BlendRect(16, 10, ScreenWidth - 32, ScreenHeight - 20, ShadowInk, 0.8);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 18, "MAKING A LEVEL", Accent, 2);
        var steps = new[]
        {
            ("1 DRAW", "PICK EARTH, STONE, WATER OR THORNS AND DRAG ON THE MAP.\nBOX DRAWS STRAIGHT EDGES. THE RIGHT BUTTON ERASES."),
            ("2 POD", "CLICK WHERE THE SPROUTLINGS START. THE DOTTED LINE SHOWS\nTHE DROP. RED IS TOO FAR TO FALL WITHOUT GLIDE."),
            ("3 DOOR", "CLICK WHERE THEIR HOME IS."),
            ("4 SETTINGS", "GIVE IT A NAME. SET HOW MANY COME OUT, HOW MANY MUST\nGET HOME, THE TIME AND THE JOBS."),
            ("5 TEST", "PLAY IT YOURSELF. WINNING IT ONCE SHOWS IT CAN BE DONE."),
            ("6 SAVE", "IT JOINS THE LIST OF LEVELS AND IS ALWAYS OPEN."),
        };
        int y = 42;
        foreach (var (name, text) in steps)
        {
            PixelFont.Draw(c, 30, y, name, Warm);
            foreach (var line in text.Split('\n'))
            {
                PixelFont.Draw(c, 96, y, line, Ink);
                y += 10;
            }
            y += 5;
        }
        PixelFont.Draw(c, 30, y + 3, "SPROUTLINGS STEP UP 6 DOTS. A HIGHER EDGE IS A WALL TO THEM.", InkDim);
        PixelFont.Draw(c, 30, y + 14, "1-7 TOOLS   +/- SIZE   CTRL+Z UNDO   CTRL+Y REDO   CTRL+S SAVE", InkDim);
        PixelFont.DrawCentered(c, ScreenWidth / 2, ScreenHeight - 22, "CLICK TO GO BACK", Accent);
    }

    // ---- Name, numbers and jobs --------------------------------------------------------------

    private enum TextField { None, Name, Tip }

    private const int SetupLeft = 24, SetupTop = 104, SetupRow = 17;
    private static readonly Box NameBox = new(66, 32, 156, 15);
    private static readonly Box TipBox = new(66, 52, 392, 46);
    private static readonly Box SetupDone = new(195, 242, 90, 18);

    private TextField _typing;
    private int _caret;

    /// <summary>A name or tip is being typed, so letters are text and not shortcuts.</summary>
    public bool IsTyping => _typing != TextField.None && Screen == Screen.Setup;

    /// <summary>One line with a value and a - and + button.</summary>
    private sealed record Stepper(string Label, Skill? Job, Box Less, Box More, Func<LevelData, string> Value, Action<LevelData, int> Change);

    private static readonly Stepper[] Steppers = MakeSteppers();
    private Stepper? _held;
    private int _heldStep;
    private double _heldFor;

    private static Stepper[] MakeSteppers()
    {
        Stepper Left(int row, string label, Func<LevelData, string> value, Action<LevelData, int> change) =>
            new(label, null, new Box(116, SetupTop + row * SetupRow, 16, 14), new Box(194, SetupTop + row * SetupRow, 16, 14), value, change);
        static int Add(int value, int step, int min, int max) => Math.Clamp(value + step, min, max);
        var themes = Enum.GetValues<Theme>().Length;
        var list = new List<Stepper>
        {
            Left(0, "LOOK", d => LevelText.ThemeName(d.Theme).ToUpperInvariant(), (d, s) => d.Theme = (Theme)(((int)d.Theme + s + themes) % themes)),
            Left(1, "SPROUTLINGS", d => d.Count.ToString(), (d, s) =>
            {
                d.Count = Add(d.Count, s, LevelData.MinCount, LevelData.MaxCount);
                d.Needed = Math.Min(d.Needed, d.Count);
            }),
            Left(2, "MUST GET HOME", d => d.Needed.ToString(), (d, s) => d.Needed = Add(d.Needed, s, LevelData.MinCount, d.Count)),
            Left(3, "PACE (1-99)", d => d.Pace.ToString(), (d, s) => d.Pace = Add(d.Pace, s, LevelData.MinPace, LevelData.MaxPace)),
            Left(4, "TIME", d => FormatTime(d.TimeSeconds * World.TicksPerSecond), (d, s) => d.TimeSeconds = Add(d.TimeSeconds, s * 10, LevelData.MinTime, LevelData.MaxTime)),
        };
        for (int i = 0; i < Skills.All.Length; i++)
        {
            int job = i, y = SetupTop + i * SetupRow;
            list.Add(new Stepper(Skills.Name(Skills.All[i]), Skills.All[i], new Box(350, y, 16, 14), new Box(404, y, 16, 14),
                d => d.Jobs[job].ToString(), (d, s) => d.Jobs[job] = Add(d.Jobs[job], s, 0, LevelData.MaxJobs)));
        }
        return list.ToArray();
    }

    private void ClickSetup(int x, int y, bool right)
    {
        if (right) return;
        StopTyping();
        if (HitButton(SetupDone, x, y)) { _sound.Play(SoundId.Click); Screen = Screen.Editor; return; }
        if (HitButton(NameBox, x, y)) { StartTyping(TextField.Name, x, y); return; }
        if (HitButton(TipBox, x, y)) { StartTyping(TextField.Tip, x, y); return; }
        foreach (var s in Steppers)
        {
            int step = HitButton(s.Less, x, y) ? -1 : HitButton(s.More, x, y) ? 1 : 0;
            if (step == 0) continue;
            _sound.Play(SoundId.Click);
            s.Change(_editor!.Data, step);
            (_held, _heldStep, _heldFor) = (s, step, 0);
            return;
        }
    }

    /// <summary>Keeps a number going while its button is held down.</summary>
    private void HoldStepper(double seconds)
    {
        if (_held is null || Screen != Screen.Setup || _editor is null) return;
        const double wait = 0.4, every = 0.05;
        double before = _heldFor;
        _heldFor += seconds;
        int Steps(double t) => t < wait ? 0 : 1 + (int)((t - wait) / every);
        for (int i = Steps(before); i < Steps(_heldFor); i++) _held.Change(_editor.Data, _heldStep);
    }

    private void WheelSetup(int step)
    {
        foreach (var s in Steppers)
            if (_mouseY >= s.Less.Y && _mouseY < s.Less.Y + s.Less.H && _mouseX >= s.Less.X && _mouseX < s.More.X + s.More.W)
                s.Change(_editor!.Data, step);
    }

    private string TypedText
    {
        get => _typing == TextField.Name ? _editor!.Data.Name : _editor!.Data.Tip;
        set
        {
            if (_typing == TextField.Name) _editor!.Data.Name = value;
            else _editor!.Data.Tip = value;
        }
    }

    private void StartTyping(TextField field, int x, int y)
    {
        _typing = field;
        var box = field == TextField.Name ? NameBox : TipBox;
        var rows = TextRows(TypedText, box);
        var (start, length) = rows[Math.Clamp((y - box.Y - 4) / 10, 0, rows.Count - 1)];
        _caret = start + Math.Clamp((x - box.X - 4 + PixelFont.Advance / 2) / PixelFont.Advance, 0, length);
        _sound.Play(SoundId.Click);
    }

    private void StopTyping()
    {
        if (_typing == TextField.None) return;
        TypedText = TypedText.Trim();
        _typing = TextField.None;
    }

    /// <summary>A typed character. Backspace comes as '\b'.</summary>
    public void TextInput(char ch)
    {
        if (!IsTyping || _dialog is not null) return;
        var text = TypedText;
        if (ch == '\b')
        {
            if (_caret == 0) return;
            TypedText = text.Remove(--_caret, 1);
            return;
        }
        if (char.IsControl(ch)) return;
        int max = _typing == TextField.Name ? LevelData.MaxName : LevelData.MaxTip;
        if (text.Length >= max || (ch != ' ' && !PixelFont.Has(ch)))
        {
            _sound.Play(SoundId.Denied);
            return;
        }
        TypedText = text.Insert(_caret++, ch.ToString());
    }

    private void KeyWhileTyping(GameKey key)
    {
        var text = TypedText;
        switch (key)
        {
            case GameKey.Enter or GameKey.Escape: StopTyping(); break;
            case GameKey.TextLeft: _caret = Math.Max(0, _caret - 1); break;
            case GameKey.TextRight: _caret = Math.Min(text.Length, _caret + 1); break;
            case GameKey.TextHome: _caret = 0; break;
            case GameKey.TextEnd: _caret = text.Length; break;
            case GameKey.TextDelete: if (_caret < text.Length) TypedText = text.Remove(_caret, 1); break;
        }
    }

    /// <summary>Breaks text into rows for a box, keeping every character so the caret can be placed.</summary>
    private static List<(int Start, int Length)> TextRows(string text, Box box)
    {
        int width = (box.W - 8) / PixelFont.Advance;
        var rows = new List<(int, int)>();
        int start = 0;
        while (text.Length - start > width)
        {
            int space = text.LastIndexOf(' ', start + width - 1, width);
            int next = space < 0 ? start + width : space + 1;
            rows.Add((start, next - start - (space < 0 ? 0 : 1)));
            start = next;
        }
        rows.Add((start, text.Length - start));
        return rows;
    }

    private void DrawTextBox(Canvas c, TextField field, Box box, string text)
    {
        bool active = _typing == field;
        c.FillRect(box.X, box.Y, box.W, box.H, active ? ButtonHi : ButtonBg);
        c.Rect(box.X, box.Y, box.W, box.H, active ? Accent : HitButton(box, _mouseX, _mouseY) ? InkDim : PanelEdge);
        if (text.Length == 0 && !active) PixelFont.Draw(c, box.X + 4, box.Y + 4, "CLICK TO TYPE", InkDim);
        var rows = TextRows(text, box);
        for (int i = 0; i < rows.Count; i++)
        {
            var (start, length) = rows[i];
            int y = box.Y + 4 + i * 10;
            PixelFont.Draw(c, box.X + 4, y, text.Substring(start, length), Ink);
            bool here = _caret >= start && (i == rows.Count - 1 || _caret < rows[i + 1].Start);
            if (active && here && (Frame / 15) % 2 == 0) c.FillRect(box.X + 3 + (_caret - start) * PixelFont.Advance, y - 1, 1, 9, Warm);
        }
    }

    private void DrawSetup(Canvas c)
    {
        var data = _editor!.Data;
        DrawMenuBackdrop(c, data.Theme);
        c.BlendRect(12, 6, ScreenWidth - 24, ScreenHeight - 12, ShadowInk, 0.82);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 12, "LEVEL SETTINGS", Accent, 2);
        PixelFont.Draw(c, SetupLeft, NameBox.Y + 4, "NAME", Warm);
        DrawTextBox(c, TextField.Name, NameBox, data.Name);
        PixelFont.Draw(c, SetupLeft, TipBox.Y + 4, "TIP", Warm);
        DrawTextBox(c, TextField.Tip, TipBox, data.Tip);
        foreach (var s in Steppers)
        {
            int y = s.Less.Y + 4;
            if (s.Job is { } job)
            {
                Sprites.DrawIcon(c, 272, y - 3, job, false);
                PixelFont.Draw(c, 294, y, s.Label, Warm);
            }
            else PixelFont.Draw(c, SetupLeft, y, s.Label, Warm);
            DrawButton(c, s.Less, s.Label == "LOOK" ? "<" : "-");
            DrawButton(c, s.More, s.Label == "LOOK" ? ">" : "+");
            PixelFont.DrawCentered(c, (s.Less.X + s.More.X + s.More.W) / 2, y, s.Value(data), Ink);
        }
        PixelFont.Draw(c, SetupLeft, SetupTop + 5 * SetupRow + 6, "HOLD - OR + TO GO FASTER.", InkDim);
        PixelFont.Draw(c, SetupLeft, SetupTop + 5 * SetupRow + 17, "WAKE AND PUFF ARE ALWAYS FREE.", InkDim);
        if (data.Problem() is { } problem) PixelFont.DrawCentered(c, ScreenWidth / 2, 229, "NOT READY YET: " + problem, Bad);
        DrawButton(c, SetupDone, "DONE");
    }
}

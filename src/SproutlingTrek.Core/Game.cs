using SproutlingTrek.Core.Graphics;

namespace SproutlingTrek.Core;

public enum Screen
{
    Title,
    Help,
    LevelSelect,
    Intro,
    Playing,
    Results,
    /// <summary>The list for adding, changing and removing levels.</summary>
    Workshop,
    /// <summary>Drawing a level's map.</summary>
    Editor,
    /// <summary>A level's name, numbers and jobs.</summary>
    Setup,
    EditorHelp,
}

public enum GameKey
{
    Enter,
    Escape,
    Pause,
    Fast,
    PaceUp,
    PaceDown,
    Restart,
    End,
    Help,
    ToggleSound,
    ToggleMusic,
    Skill1, Skill2, Skill3, Skill4, Skill5, Skill6, Skill7, Skill8, Skill9,
    NextSkill,
    PrevSkill,
    Undo, Redo, Save,
    // while typing a level's name or tip
    TextLeft, TextRight, TextHome, TextEnd, TextDelete,
}

/// <summary>
/// The whole game: menus, a running level, the bottom panel and input. Draws into a 480x270 canvas.
/// The host only has to call <see cref="Advance"/>, <see cref="Render"/> and the input methods.
/// </summary>
public sealed partial class Game : IGameEvents
{
    public const int ScreenWidth = 480;
    public const int ScreenHeight = 270;
    public const int PanelTop = World.PlayHeight;
    private const int ButtonTop = PanelTop + 13;
    private const int ButtonHeight = 36;
    private const int FastFactor = 3;

    private readonly LevelBook _book;
    private readonly IProgressStore _store;
    private readonly ISoundOut _sound;
    private readonly Progress _progress;

    private World? _world;
    private WorldRenderer? _renderer;
    private double _tickAccumulator;
    private double _clock;
    private int _mouseX = -1, _mouseY = -1;
    private bool _enoughHomeShown;
    private int _levelIndex;
    private int _page;
    private string _toast = "";
    private int _toastUntilFrame;
    private bool _resultsWon;
    private int _resultsPercent;

    public Game(IReadOnlyList<LevelDef> levels, IProgressStore store, ISoundOut sound, ILevelStore? levelStore = null)
    {
        if (levels.Count == 0) throw new ArgumentException("At least one level is needed.", nameof(levels));
        _book = new LevelBook(levels, levelStore ?? new MemoryLevelStore());
        _store = store;
        _sound = sound;
        _progress = store.Load();
        _progress.Unlocked = Math.Clamp(_progress.Unlocked, 1, levels.Count);
        // Someone who had already won the last trek of an older version gets the next new one straight away.
        while (_progress.Unlocked < levels.Count && _progress.BestPercent.ContainsKey(_progress.Unlocked - 1)) _progress.Unlocked++;
        _sound.SoundOn = _progress.SoundOn;
        _sound.MusicOn = _progress.MusicOn;
    }

    public Screen Screen { get; private set; } = Screen.Title;
    public World? World => _world;
    public LevelBook Book => _book;
    /// <summary>Place of the current level among the playable ones.</summary>
    public int LevelIndex => _levelIndex;
    public Skill SelectedSkill { get; private set; } = Skill.Glide;
    public bool Paused { get; private set; }
    public bool Fast { get; private set; }
    public Progress Progress => _progress;
    public bool WantsQuit { get; private set; }

    /// <summary>The "finish this trek now?" question is showing. The trek stands still meanwhile.</summary>
    public bool AskingToFinish { get; private set; }

    /// <summary>Animation frame counter, 30 per second of real time.</summary>
    public int Frame => (int)(_clock * 30);

    // ---- Flow ------------------------------------------------------------------------

    /// <summary>The level being played. Null during a test play from the editor.</summary>
    private LevelEntry? Current => _testing ? null : _book.Playable[_levelIndex];

    /// <summary>
    /// The player's own levels are always open. The treks open one after the other, and one that
    /// was removed or isn't finished doesn't hold up the next.
    /// </summary>
    public bool IsOpen(LevelEntry entry) => entry.Trek is not { } n || n < _progress.Unlocked ||
        !_book.Playable.Any(e => e.Trek is { } m && m >= _progress.Unlocked - 1 && m < n);

    /// <summary>The best result on a level, or null. An original trek and the player's version of it count apart.</summary>
    public int? Best(LevelEntry entry)
    {
        int best;
        return (entry is { Trek: { } n, IsChanged: false }
            ? _progress.BestPercent.TryGetValue(n, out best)
            : _progress.OwnBest.TryGetValue(entry.Id, out best)) ? best : null;
    }

    public void StartLevel(int index)
    {
        if (_book.Playable.Count == 0) return;
        _testing = false;
        _levelIndex = Math.Clamp(index, 0, _book.Playable.Count - 1);
        Begin(_book.Playable[_levelIndex].Def!);
        Screen = Screen.Intro;
    }

    private void Begin(LevelDef level)
    {
        _world = new World(level, this);
        _renderer = new WorldRenderer(_world.Level, _world.Terrain);
        _tickAccumulator = 0;
        Paused = false;
        Fast = false;
        AskingToFinish = false;
        _enoughHomeShown = false;
        _toastUntilFrame = 0;
        SelectedSkill = Skills.All.FirstOrDefault(s => _world.SkillsLeft(s) > 0, Skill.Glide);
    }

    private void BeginPlay()
    {
        Screen = Screen.Playing;
        _sound.Play(SoundId.Click);
    }

    private void ShowResults()
    {
        var w = _world!;
        AskingToFinish = false;
        _toastUntilFrame = 0;
        _resultsWon = w.Won;
        _resultsPercent = (int)Math.Floor(w.SavedCount * 100.0 / w.Level.Count);
        if (_resultsWon && Current is { } level)
        {
            int best = Math.Max(Best(level) ?? 0, _resultsPercent);
            if (level is { Trek: { } n, IsChanged: false }) _progress.BestPercent[n] = best;
            else _progress.OwnBest[level.Id] = best;
            if (level.Trek is { } trek) _progress.Unlocked = Math.Max(_progress.Unlocked, Math.Min(_book.BuiltInCount, trek + 2));
            _store.Save(_progress);
        }
        Screen = Screen.Results;
        _sound.Play(_resultsWon ? SoundId.Win : SoundId.Lose);
    }

    public void Advance(double seconds)
    {
        seconds = Math.Clamp(seconds, 0, 0.25);
        _clock += seconds;
        HoldStepper(seconds);
        if (Screen != Screen.Playing || _world is null || Paused || AskingToFinish) return;
        _tickAccumulator += seconds * World.TicksPerSecond * (Fast ? FastFactor : 1);
        while (_tickAccumulator >= 1)
        {
            _tickAccumulator -= 1;
            _world.Step();
            if (_world.IsOver)
            {
                ShowResults();
                return;
            }
        }
    }

    /// <summary>Runs exactly one simulation tick (used by tests).</summary>
    public void StepOnce()
    {
        if (Screen != Screen.Playing || _world is null) return;
        _world.Step();
        if (_world.IsOver) ShowResults();
    }

    // ---- IGameEvents -----------------------------------------------------------------

    void IGameEvents.Released(Walker w) => _sound.Play(SoundId.Pop);
    void IGameEvents.Assigned(Walker w, Skill skill) => _sound.Play(skill == Skill.Wake ? SoundId.Wake : SoundId.Assign);
    void IGameEvents.Saved(Walker w)
    {
        _sound.Play(SoundId.Saved);
        if (_enoughHomeShown || _world is not { Won: true, IsOver: false }) return;
        _enoughHomeShown = true;
        if (_world.SavedCount < _world.Level.Count) ShowToast("ENOUGH ARE HOME! FINISH NOW (N) OR SAVE A FEW MORE", 150);
    }
    void IGameEvents.Lost(Walker w, LossKind kind)
    {
        if (kind == LossKind.Splat) _sound.Play(SoundId.Splat);
        else if (kind == LossKind.Drowned) _sound.Play(SoundId.Bloop);
        else if (kind == LossKind.WentToSeed) _sound.Play(SoundId.Puff);
    }
    void IGameEvents.PlanksRunningLow(Walker w) => _sound.Play(SoundId.Clink);

    // ---- Input -----------------------------------------------------------------------

    public void MouseMove(int x, int y)
    {
        _mouseX = x;
        _mouseY = y;
        if (Screen == Screen.Editor) _editor!.Drag(x, y);
    }

    public void MouseUp(int x, int y)
    {
        MouseMove(x, y);
        LetGo();
    }

    /// <summary>The mouse button is up, or the window lost track of it.</summary>
    public void LetGo()
    {
        _editor?.Release();
        _held = null;
    }

    public void MouseDown(int x, int y, bool right)
    {
        MouseMove(x, y);
        if (_dialog is not null)
        {
            ClickDialog(x, y);
            return;
        }
        switch (Screen)
        {
            case Screen.Title:
                if (right) return;
                if (HitButton(TitleHelpButton, x, y)) { Screen = Screen.Help; _sound.Play(SoundId.Click); }
                else if (HitButton(TitleEditButton, x, y)) { _sound.Play(SoundId.Click); OpenWorkshop(); }
                else if (HitButton(TitleQuitButton, x, y)) WantsQuit = true;
                else { Screen = Screen.LevelSelect; _sound.Play(SoundId.Click); }
                break;
            case Screen.Help:
                Screen = Screen.Title;
                _sound.Play(SoundId.Click);
                break;
            case Screen.LevelSelect:
                if (right) { Screen = Screen.Title; return; }
                if (HitButton(BackButton, x, y)) { Screen = Screen.Title; _sound.Play(SoundId.Click); return; }
                if (HitButton(EditLevelsButton, x, y)) { _sound.Play(SoundId.Click); OpenWorkshop(); return; }
                if (ClickPages(SelectPages, _book.Playable.Count, x, y)) return;
                foreach (int i in OnPage(_book.Playable.Count))
                {
                    if (!HitButton(LevelCard(i % CardsPerPage), x, y)) continue;
                    if (IsOpen(_book.Playable[i]))
                    {
                        _sound.Play(SoundId.Click);
                        StartLevel(i);
                    }
                    else _sound.Play(SoundId.Denied);
                    return;
                }
                break;
            case Screen.Intro:
                if (right) { Screen = Screen.LevelSelect; return; }
                BeginPlay();
                break;
            case Screen.Playing:
                if (AskingToFinish)
                {
                    if (!right && HitButton(FinishYesButton, x, y)) FinishNow();
                    else if (right || HitButton(FinishNoButton, x, y)) KeepGoing();
                    return;
                }
                if (right) { TogglePause(); return; }
                if (y >= PanelTop) ClickPanel(x, y);
                else ClickPlayfield(x, y);
                break;
            case Screen.Results:
                if (HitButton(ResultsRetryButton, x, y)) { _sound.Play(SoundId.Click); Retry(); }
                else if (HitButton(ResultsNextButton, x, y) && CanGoNext) { _sound.Play(SoundId.Click); StartLevel(_levelIndex + 1); }
                else if (HitButton(ResultsMenuButton, x, y)) { _sound.Play(SoundId.Click); LeaveLevel(); }
                break;
            case Screen.Workshop: ClickWorkshop(x, y, right); break;
            case Screen.Editor: ClickEditor(x, y, right); break;
            case Screen.Setup: ClickSetup(x, y, right); break;
            case Screen.EditorHelp:
                Screen = Screen.Editor;
                _sound.Play(SoundId.Click);
                break;
        }
    }

    /// <summary>From the results: a trek shows its introduction again, a test play starts straight away.</summary>
    private void Retry()
    {
        if (_testing) StartTest();
        else StartLevel(_levelIndex);
    }

    /// <summary>Back to where the level was started from.</summary>
    private void LeaveLevel()
    {
        Screen = _testing ? Screen.Editor : Screen.LevelSelect;
        _testing = false;
    }

    public void Wheel(int notches)
    {
        if (_dialog is not null) return;
        if (Screen == Screen.Editor) _editor!.ChangeSize(Math.Sign(notches));
        if (Screen == Screen.Setup) WheelSetup(Math.Sign(notches));
        if (Screen is Screen.LevelSelect or Screen.Workshop) TurnPage(-Math.Sign(notches));
        if (Screen != Screen.Playing) return;
        for (int i = 0; i < Math.Abs(notches); i++) KeyDown(notches > 0 ? GameKey.PrevSkill : GameKey.NextSkill);
    }

    public void KeyDown(GameKey key)
    {
        if (_dialog is not null)
        {
            KeyInDialog(key);
            return;
        }
        if (IsTyping)
        {
            KeyWhileTyping(key);
            return;
        }
        if (key == GameKey.ToggleSound)
        {
            _sound.SoundOn = _progress.SoundOn = !_progress.SoundOn;
            ShowToast(_progress.SoundOn ? "SOUND ON" : "SOUND OFF");
            _store.Save(_progress);
            return;
        }
        if (key == GameKey.ToggleMusic)
        {
            _sound.MusicOn = _progress.MusicOn = !_progress.MusicOn;
            ShowToast(_progress.MusicOn ? "MUSIC ON" : "MUSIC OFF");
            _store.Save(_progress);
            return;
        }

        switch (Screen)
        {
            case Screen.Title:
                if (key == GameKey.Escape) WantsQuit = true;
                else if (key == GameKey.Help) Screen = Screen.Help;
                else if (key == GameKey.Enter) Screen = Screen.LevelSelect;
                break;
            case Screen.Help:
                Screen = Screen.Title;
                break;
            case Screen.LevelSelect:
                if (key == GameKey.Escape) Screen = Screen.Title;
                else if (key == GameKey.Enter) StartLevel(NewestOpenTrek());
                break;
            case Screen.Intro:
                if (key == GameKey.Escape) Screen = Screen.LevelSelect;
                else if (key == GameKey.Enter) BeginPlay();
                break;
            case Screen.Playing:
                HandlePlayKey(key);
                break;
            case Screen.Results:
                if (key == GameKey.Enter)
                {
                    if (_testing && _resultsWon) LeaveLevel();
                    else if (_resultsWon && CanGoNext) StartLevel(_levelIndex + 1);
                    else Retry();
                }
                else if (key == GameKey.Restart) Retry();
                else if (key == GameKey.Escape) LeaveLevel();
                break;
            case Screen.Workshop: KeyInWorkshop(key); break;
            case Screen.Editor: KeyInEditor(key); break;
            case Screen.Setup:
                if (key is GameKey.Escape or GameKey.Enter) Screen = Screen.Editor;
                break;
            case Screen.EditorHelp:
                Screen = Screen.Editor;
                break;
        }
    }

    private int NewestOpenTrek()
    {
        int newest = 0;
        for (int i = 0; i < _book.Playable.Count; i++)
            if (_book.Playable[i] is { IsOwn: false } e && IsOpen(e)) newest = i;
        return newest;
    }

    private void HandlePlayKey(GameKey key)
    {
        var w = _world!;
        if (AskingToFinish)
        {
            if (key is GameKey.End or GameKey.Enter) FinishNow();
            else if (key is GameKey.Escape or GameKey.Pause) KeepGoing();
            return;
        }
        switch (key)
        {
            case GameKey.Escape: LeaveLevel(); break;
            case GameKey.Pause: TogglePause(); break;
            case GameKey.Fast: Fast = !Fast; _sound.Play(SoundId.Click); break;
            case GameKey.PaceUp: w.ChangePace(+5); break;
            case GameKey.PaceDown: w.ChangePace(-5); break;
            case GameKey.Restart:
                Retry();
                if (Screen == Screen.Intro) BeginPlay();
                break;
            case GameKey.End: AskToFinish(); break;
            case >= GameKey.Skill1 and <= GameKey.Skill9:
                SelectSkill((Skill)(key - GameKey.Skill1));
                break;
            case GameKey.NextSkill:
                SelectSkill((Skill)(((int)SelectedSkill + 1) % Skills.OnBar.Length));
                break;
            case GameKey.PrevSkill:
                SelectSkill((Skill)(((int)SelectedSkill + Skills.OnBar.Length - 1) % Skills.OnBar.Length));
                break;
        }
    }

    /// <summary>Called when the window loses focus.</summary>
    public void PauseIfPlaying()
    {
        LetGo();
        if (Screen == Screen.Playing) Paused = true;
    }

    private void TogglePause()
    {
        Paused = !Paused;
        _sound.Play(SoundId.Click);
    }

    private void SelectSkill(Skill s)
    {
        SelectedSkill = s;
        _sound.Play(SoundId.Click);
    }

    private void AskToFinish()
    {
        AskingToFinish = true;
        _toastUntilFrame = 0;
        _sound.Play(SoundId.Click);
    }

    private void KeepGoing()
    {
        AskingToFinish = false;
        _sound.Play(SoundId.Click);
    }

    private void FinishNow()
    {
        _world!.EndNow();
        ShowResults();
    }

    private void ShowToast(string text, int frames = 75)
    {
        _toast = text;
        _toastUntilFrame = Frame + frames;
    }

    private void ClickPlayfield(int x, int y)
    {
        var w = _world!;
        var target = w.WalkerAt(x, y, SelectedSkill);
        if (target is null) return;
        if (w.SkillsLeft(SelectedSkill) <= 0)
        {
            _sound.Play(SoundId.Denied);
            ShowToast("NO " + Skills.Name(SelectedSkill) + " JOBS LEFT");
            return;
        }
        if (w.TryAssign(target, SelectedSkill)) return;
        _sound.Play(SoundId.Denied);
        if (SelectedSkill == Skill.Wake) ShowToast("ONLY A HALTER CAN BE WOKEN");
        else if (target.State == WalkerState.Halting) ShowToast("PICK WAKE (8) TO SEND A HALTER ON ITS WAY");
    }

    /// <summary>Hands the selected job to the walker nearest a point. Returns true if it was given.</summary>
    public bool AssignAt(int x, int y)
    {
        if (Screen != Screen.Playing || _world is null) return false;
        var target = _world.WalkerAt(x, y, SelectedSkill);
        return target is not null && _world.TryAssign(target, SelectedSkill);
    }

    public void Select(Skill s) => SelectedSkill = s;

    private void ClickPanel(int x, int y)
    {
        if (y < ButtonTop) return;
        switch (BarButtonAt(x))
        {
            case 0: _world!.ChangePace(-5); _sound.Play(SoundId.Click); break;
            case 1: _world!.ChangePace(+5); _sound.Play(SoundId.Click); break;
            case >= FirstJob and <= LastJob and var b: SelectSkill((Skill)(b - FirstJob)); break;
            case PauseButton: TogglePause(); break;
            case FastButton: Fast = !Fast; _sound.Play(SoundId.Click); break;
            case FinishButton: AskToFinish(); break;
        }
    }

    // ---- Layout helpers --------------------------------------------------------------

    private readonly record struct Box(int X, int Y, int W, int H);

    // The bottom bar, left to right: pace -, pace +, the nine jobs, pause, fast, finish.
    private const int FirstJob = 2, LastJob = 10, PauseButton = 11, FastButton = 12, FinishButton = 13;
    private static readonly int[] BarWidths = { 26, 26, 34, 34, 34, 34, 34, 34, 34, 34, 34, 36, 34, 52 };

    private static (int X, int W) BarButton(int b) => (BarWidths.Take(b).Sum(), BarWidths[b]);

    private static int BarButtonAt(int x)
    {
        for (int b = 0, left = 0; b < BarWidths.Length; left += BarWidths[b], b++)
            if (x >= left && x < left + BarWidths[b]) return b;
        return -1;
    }

    private static bool HitButton(Box b, int x, int y) => x >= b.X && x < b.X + b.W && y >= b.Y && y < b.Y + b.H;

    private static readonly Box TitleHelpButton = new(95, 214, 90, 18);
    private static readonly Box TitleEditButton = new(195, 214, 90, 18);
    private static readonly Box TitleQuitButton = new(295, 214, 90, 18);
    private static readonly Box BackButton = new(10, 246, 70, 18);
    private static readonly Box EditLevelsButton = new(380, 246, 90, 18);
    private static readonly Box ResultsRetryButton = new(70, 200, 100, 20);
    private static readonly Box ResultsNextButton = new(190, 200, 100, 20);
    private static readonly Box ResultsMenuButton = new(310, 200, 100, 20);
    private static readonly Box FinishYesButton = new(116, 126, 110, 20);
    private static readonly Box FinishNoButton = new(254, 126, 110, 20);

    private bool CanGoNext => !_testing && _levelIndex + 1 < _book.Playable.Count && IsOpen(_book.Playable[_levelIndex + 1]);

    // ---- Pages of level cards -----------------------------------------------------------

    private const int CardsPerPage = 16;

    /// <summary>Where the page arrows stand: the left one, the right one, and the page number between them.</summary>
    private readonly record struct PageArrows(Box Back, Box Forward);

    private static readonly PageArrows SelectPages = new(new Box(192, 246, 24, 18), new Box(264, 246, 24, 18));

    private int CardCount => Screen == Screen.Workshop ? _book.All.Count : _book.Playable.Count;

    private static int PageCount(int cards) => Math.Max(1, (cards + CardsPerPage - 1) / CardsPerPage);

    private void TurnPage(int delta) => _page = Math.Clamp(_page + delta, 0, PageCount(CardCount) - 1);

    /// <summary>The places in the list that show on this page.</summary>
    private IEnumerable<int> OnPage(int cards)
    {
        int first = Math.Min(_page, PageCount(cards) - 1) * CardsPerPage;
        return Enumerable.Range(first, Math.Min(CardsPerPage, cards - first));
    }

    private bool ClickPages(PageArrows a, int cards, int x, int y)
    {
        if (PageCount(cards) == 1) return false;
        int step = HitButton(a.Back, x, y) ? -1 : HitButton(a.Forward, x, y) ? 1 : 0;
        if (step == 0) return false;
        TurnPage(step);
        _sound.Play(SoundId.Click);
        return true;
    }

    private void DrawPages(Canvas c, PageArrows a, int cards)
    {
        int pages = PageCount(cards), page = Math.Min(_page, pages - 1);
        if (pages == 1) return;
        DrawButton(c, a.Back, "<", page > 0);
        DrawButton(c, a.Forward, ">", page < pages - 1);
        PixelFont.DrawCentered(c, (a.Back.X + a.Back.W + a.Forward.X) / 2, a.Back.Y + 6, $"{page + 1}/{pages}", Ink, 1, ShadowInk);
    }

    private static Box LevelCard(int i)
    {
        int cols = 4;
        int cw = 108, ch = 44, gap = 8, rowGap = 5;
        int totalW = cols * cw + (cols - 1) * gap;
        int x0 = (ScreenWidth - totalW) / 2;
        int row = i / cols, col = i % cols;
        return new Box(x0 + col * (cw + gap), 42 + row * (ch + rowGap), cw, ch);
    }

    // ---- Drawing ---------------------------------------------------------------------

    private static readonly int Ink = Canvas.Hex(0xF4F1E8);
    private static readonly int InkDim = Canvas.Hex(0x9AA0B8);
    private static readonly int Accent = Canvas.Hex(0x9BE84F);
    private static readonly int Warm = Canvas.Hex(0xFFD86B);
    private static readonly int Bad = Canvas.Hex(0xFF7A6B);
    private static readonly int ShadowInk = Canvas.Hex(0x10121E);
    private static readonly int PanelBg = Canvas.Hex(0x1A1D2E);
    private static readonly int PanelEdge = Canvas.Hex(0x3A3F5C);
    private static readonly int ButtonBg = Canvas.Hex(0x262A40);
    private static readonly int ButtonHi = Canvas.Hex(0x3A4166);

    public void Render(Canvas c)
    {
        switch (Screen)
        {
            case Screen.Title: DrawTitle(c); break;
            case Screen.Help: DrawHelp(c); break;
            case Screen.LevelSelect: DrawLevelSelect(c); break;
            case Screen.Intro: DrawIntro(c); break;
            case Screen.Playing: DrawPlaying(c); break;
            case Screen.Results: DrawResults(c); break;
            case Screen.Workshop: DrawWorkshop(c); break;
            case Screen.Editor: DrawEditor(c); break;
            case Screen.Setup: DrawSetup(c); break;
            case Screen.EditorHelp: DrawEditorHelp(c); break;
        }
        if (_dialog is not null) DrawDialog(c, _dialog);
        if (Frame < _toastUntilFrame && _toast.Length > 0)
        {
            int tw = PixelFont.Measure(_toast) + 10;
            int ty = Screen is Screen.Playing or Screen.Editor ? 8 : Screen == Screen.Workshop ? 30 : ScreenHeight - 18;
            c.BlendRect((ScreenWidth - tw) / 2, ty - 3, tw, 13, ShadowInk, 0.75);
            PixelFont.DrawCentered(c, ScreenWidth / 2, ty, _toast, Warm);
        }
        DrawCursor(c);
    }

    private void DrawMenuBackdrop(Canvas c, Theme theme)
    {
        var p = WorldRenderer.PaletteFor(theme);
        for (int y = 0; y < ScreenHeight; y++)
        {
            int col = Canvas.Mix(p.SkyTop, p.SkyBottom, y / (double)ScreenHeight);
            c.FillRect(0, y, ScreenWidth, 1, col);
        }
        for (int x = 0; x < ScreenWidth; x++)
        {
            int ground = (int)(ScreenHeight - 30 + 6 * Math.Sin(x * 0.03) + 3 * Math.Sin(x * 0.11 + 2));
            for (int y = ground; y < ScreenHeight; y++)
                c.Set(x, y, y - ground < 2 ? p.EarthTop : Canvas.Shade(p.Earth, 0.9 + (WorldRenderer.Hash(x, y) % 20) / 100.0));
            if (WorldRenderer.Hash(x, 99) % 97 == 0)
                for (int y = 0; y < ScreenHeight - 80; y++)
                    if (WorldRenderer.Hash(x, y) % 300 == 0) c.Set(x, y, Ink);
        }
    }

    private void DrawTitle(Canvas c)
    {
        DrawMenuBackdrop(c, Theme.Meadow);
        int f = Frame;
        // a little parade of Sproutlings
        for (int i = 0; i < 6; i++)
        {
            int x = (f / 2 + i * 85) % (ScreenWidth + 40) - 20;
            int ground = (int)(ScreenHeight - 30 + 6 * Math.Sin(x * 0.03) + 3 * Math.Sin(x * 0.11 + 2));
            Sprites.DrawBig(c, x - 3, ground - 9, f / 4 + i, 1, false);
        }
        int bob = (int)Math.Round(Math.Sin(f * 0.08) * 2);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 46 + bob, "SPROUTLING", Accent, 5, ShadowInk);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 92 + bob, "TREK", Warm, 5, ShadowInk);
        Sprites.DrawBig(c, ScreenWidth / 2 - 120, 88 + bob, f / 6, 4, false);
        Sprites.DrawBig(c, ScreenWidth / 2 + 92, 88 + bob, f / 6 + 2, 4, true);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 146, "GUIDE THE SPROUTLINGS HOME", Ink, 1, ShadowInk);
        if ((f / 20) % 2 == 0)
            PixelFont.DrawCentered(c, ScreenWidth / 2, 178, "CLICK OR PRESS ENTER TO PLAY", Warm, 1, ShadowInk);
        DrawButton(c, TitleHelpButton, "HOW TO PLAY");
        DrawButton(c, TitleEditButton, "EDIT LEVELS");
        DrawButton(c, TitleQuitButton, "QUIT");
    }

    private void DrawButton(Canvas c, Box b, string label, bool enabled = true)
    {
        bool hover = HitButton(b, _mouseX, _mouseY) && enabled;
        c.FillRect(b.X, b.Y, b.W, b.H, hover ? ButtonHi : ButtonBg);
        c.Rect(b.X, b.Y, b.W, b.H, hover ? Accent : PanelEdge);
        PixelFont.DrawCentered(c, b.X + b.W / 2, b.Y + (b.H - 7) / 2, label, enabled ? Ink : InkDim);
    }

    private void DrawHelp(Canvas c)
    {
        DrawMenuBackdrop(c, Theme.Cavern);
        c.BlendRect(16, 10, ScreenWidth - 32, ScreenHeight - 20, ShadowInk, 0.8);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 18, "HOW TO PLAY", Accent, 2);
        var lines = new[]
        {
            "SPROUTLINGS DROP FROM THE SEED POD AND WALK UNTIL",
            "SOMETHING STOPS THEM. GET ENOUGH OF THEM TO THE",
            "LANTERN DOOR BEFORE TIME RUNS OUT.",
            "PICK A JOB (1 TO 9), THEN CLICK A SPROUTLING TO GIVE IT.",
        };
        for (int i = 0; i < lines.Length; i++) PixelFont.Draw(c, 30, 37 + i * 10, lines[i], Ink);
        int y = 82;
        foreach (var s in Skills.OnBar)
        {
            Sprites.DrawIcon(c, 30, y - 3, s, false);
            PixelFont.Draw(c, 50, y, ((int)s + 1) + " " + Skills.Name(s), Warm);
            PixelFont.Draw(c, 130, y, Skills.Hint(s), Ink);
            y += 15;
        }
        PixelFont.Draw(c, 30, y, "SPACE/RIGHT CLICK PAUSE   F FAST   +/- PACE   R RESTART", InkDim);
        PixelFont.Draw(c, 30, y + 10, "N FINISH EARLY   S SOUND   M MUSIC   F11 FULL SCREEN", InkDim);
        PixelFont.Draw(c, 30, y + 20, "MAKE YOUR OWN: EDIT LEVELS ON THE TITLE SCREEN", InkDim);
        PixelFont.DrawCentered(c, ScreenWidth / 2, ScreenHeight - 20, "CLICK TO GO BACK", Accent);
    }

    private void DrawLevelSelect(Canvas c)
    {
        DrawMenuBackdrop(c, Theme.Frost);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 14, "CHOOSE A TREK", Ink, 2, ShadowInk);
        var levels = _book.Playable;
        foreach (int i in OnPage(levels.Count))
        {
            bool open = IsOpen(levels[i]);
            string status = !open ? "" : Best(levels[i]) is { } best ? "BEST " + best + "%" : "NEW";
            DrawLevelCard(c, i, levels[i], open, false, status, Best(levels[i]) is null ? InkDim : Accent);
        }
        if (levels.Count == 0)
            PixelFont.DrawCentered(c, ScreenWidth / 2, 120, "NO LEVELS HERE. EDIT LEVELS LETS YOU ADD ONE OR BRING TREKS BACK.", Ink, 1, ShadowInk);
        DrawButton(c, BackButton, "BACK");
        DrawButton(c, EditLevelsButton, "EDIT LEVELS");
        DrawPages(c, SelectPages, levels.Count);
    }

    /// <summary>The number of a trek, or M and a number for the player's own levels.</summary>
    private string Label(LevelEntry e) => e.Trek is { } n ? (n + 1).ToString() : "M" + (_book.All.Where(o => o.IsOwn).ToList().IndexOf(e) + 1);

    private void DrawLevelCard(Canvas c, int i, LevelEntry e, bool open, bool selected, string status, int statusColor)
    {
        var b = LevelCard(i % CardsPerPage);
        bool hover = open && _dialog is null && HitButton(b, _mouseX, _mouseY);
        c.BlendRect(b.X, b.Y, b.W, b.H, ShadowInk, hover || selected ? 0.9 : 0.72);
        c.Rect(b.X, b.Y, b.W, b.H, selected ? Warm : hover ? Accent : PanelEdge);
        var label = Label(e);
        PixelFont.Draw(c, b.X + 5, b.Y + 5, label, open ? Warm : InkDim, 2);
        int nameX = b.X + 8 + 12 * label.Length, letters = (b.X + b.W - 2 - nameX) / PixelFont.Advance;
        if (label.Length == 1) { nameX += 6; letters--; }
        var name = open ? PixelFont.Wrap(e.Name, letters * PixelFont.Advance) : new List<string> { "LOCKED" };
        for (int l = 0; l < Math.Min(2, name.Count); l++)
            PixelFont.Draw(c, nameX, b.Y + 6 + l * 9, name[l].Length > letters ? name[l][..letters] : name[l], open ? Ink : InkDim);
        PixelFont.Draw(c, b.X + 5, b.Y + b.H - 11, status, statusColor);
    }

    private void DrawIntro(Canvas c)
    {
        var w = _world!;
        _renderer!.Draw(c, w, Frame);
        DrawPanel(c);
        c.BlendRect(40, 24, ScreenWidth - 80, 172, ShadowInk, 0.82);
        c.Rect(40, 24, ScreenWidth - 80, 172, PanelEdge);
        var lvl = w.Level;
        PixelFont.DrawCentered(c, ScreenWidth / 2, 32, Current is { IsOwn: true } own ? "YOUR LEVEL " + Label(own) : "TREK " + Label(Current!), InkDim);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 44, lvl.Name, Accent, 2);
        int y = 70;
        PixelFont.DrawCentered(c, ScreenWidth / 2, y, $"{lvl.Count} SPROUTLINGS   BRING HOME {lvl.Needed} ({lvl.NeededPercent}%)", Ink);
        PixelFont.DrawCentered(c, ScreenWidth / 2, y + 11, $"PACE {lvl.Pace}   TIME {FormatTime(lvl.TimeSeconds * World.TicksPerSecond)}", Ink);
        y += 28;
        foreach (var line in PixelFont.Wrap(lvl.Tip, ScreenWidth - 110))
        {
            PixelFont.DrawCentered(c, ScreenWidth / 2, y, line, Warm);
            y += 10;
        }
        int iconsY = 150;
        var skills = Skills.OnBar.Where(s => w.SkillsLeft(s) > 0).ToList();
        int x = ScreenWidth / 2 - skills.Count * 22 + 4;
        foreach (var s in skills)
        {
            Sprites.DrawIcon(c, x, iconsY, s, false);
            PixelFont.DrawCentered(c, x + 6, iconsY + 15, Skills.IsFree(s) ? "FREE" : w.SkillsLeft(s).ToString(), Skills.IsFree(s) ? InkDim : Ink);
            x += 44;
        }
        if ((Frame / 20) % 2 == 0) PixelFont.DrawCentered(c, ScreenWidth / 2, 182, "CLICK TO START", Accent);
    }

    private static string FormatTime(int ticks)
    {
        int s = Math.Max(0, (ticks + World.TicksPerSecond - 1) / World.TicksPerSecond);
        return $"{s / 60}:{s % 60:00}";
    }

    private void DrawPlaying(Canvas c)
    {
        var w = _world!;
        _renderer!.Draw(c, w, Frame);

        // highlight the Sproutling under the cursor
        if (!AskingToFinish && _mouseY >= 0 && _mouseY < PanelTop)
        {
            var hover = w.WalkerAt(_mouseX, _mouseY, SelectedSkill);
            if (hover is not null)
            {
                bool can = w.CanAssign(hover, SelectedSkill);
                int col = !can ? Bad : SelectedSkill == Skill.Puff ? Warm : Accent;
                int bx = hover.X - 5, by = hover.Y - 11;
                // corner brackets
                foreach (var (dx, dy, sx, sy) in new[] { (0, 0, 1, 1), (11, 0, -1, 1), (0, 13, 1, -1), (11, 13, -1, -1) })
                {
                    c.Set(bx + dx, by + dy, col);
                    c.Set(bx + dx + sx, by + dy, col);
                    c.Set(bx + dx, by + dy + sy, col);
                }
                // which way a woken halter will set off
                if (can && SelectedSkill == Skill.Wake)
                    for (int k = 0; k < 4; k++)
                        c.FillRect(hover.X + hover.Dir * (8 + k), hover.Y - 4 - (3 - k), 1, 2 * (3 - k) + 1, Accent);
            }
        }
        if (Paused)
        {
            c.BlendRect(0, 0, ScreenWidth, PanelTop, ShadowInk, 0.35);
            if (!AskingToFinish) PixelFont.DrawCentered(c, ScreenWidth / 2, PanelTop / 2 - 7, "PAUSED", Ink, 2, ShadowInk);
        }
        DrawPanel(c);
        if (AskingToFinish) DrawFinishQuestion(c);
        else if (w.HaltersOnlyTicksLeft is { } left && Frame >= _toastUntilFrame)
            DrawBanner(c, "ONLY HALTERS LEFT. WAKE THEM (8) OR FINISH (N)  " + FormatTime(left));
    }

    private static void DrawBanner(Canvas c, string text)
    {
        int width = PixelFont.Measure(text) + 10;
        c.BlendRect((ScreenWidth - width) / 2, 5, width, 13, ShadowInk, 0.75);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 8, text, Warm);
    }

    private void DrawFinishQuestion(Canvas c)
    {
        var w = _world!;
        bool enough = w.HomeNow >= w.Level.Needed;
        c.BlendRect(0, 0, ScreenWidth, PanelTop, ShadowInk, 0.35);
        c.BlendRect(90, 62, ScreenWidth - 180, 96, ShadowInk, 0.9);
        c.Rect(90, 62, ScreenWidth - 180, 96, enough ? Accent : Warm);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 72, "FINISH THIS TREK NOW?", Ink, 2);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 94, $"{w.HomeNow} OF {w.Level.Count} ARE HOME. YOU NEED {w.Level.Needed}.", Ink);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 106, enough ? "THAT IS ENOUGH TO WIN." : "THAT IS NOT ENOUGH TO WIN YET.", enough ? Accent : Bad);
        DrawButton(c, FinishYesButton, "FINISH (N)");
        DrawButton(c, FinishNoButton, "KEEP GOING (ESC)");
    }

    private void DrawPanel(Canvas c)
    {
        var w = _world!;
        c.FillRect(0, PanelTop, ScreenWidth, ScreenHeight - PanelTop, PanelBg);
        c.FillRect(0, PanelTop, ScreenWidth, 1, PanelEdge);

        // info line
        string label = "";
        if (Screen == Screen.Playing && _mouseY >= 0 && _mouseY < PanelTop)
        {
            var hover = w.WalkerAt(_mouseX, _mouseY, SelectedSkill);
            if (hover is not null)
            {
                int n = w.WalkersAt(_mouseX, _mouseY);
                label = hover.Label + (n > 1 ? " " + n : "");
                if (hover.CanCling || hover.CanGlide) label += hover.CanCling && hover.CanGlide ? " +CG" : hover.CanCling ? " +C" : " +G";
            }
        }
        else if (Screen == Screen.Playing && _mouseY >= ButtonTop && BarButtonAt(_mouseX) is >= FirstJob and <= LastJob and var over)
            label = Skills.Name((Skill)(over - FirstJob));
        int home = (int)Math.Floor(w.SavedCount * 100.0 / w.Level.Count);
        PixelFont.Draw(c, 4, PanelTop + 3, label, Accent);
        PixelFont.Draw(c, 118, PanelTop + 3, "OUT " + w.Out, Ink);
        PixelFont.Draw(c, 178, PanelTop + 3, "HOME " + home + "%", home >= w.Level.NeededPercent ? Accent : Ink);
        PixelFont.Draw(c, 262, PanelTop + 3, "NEED " + w.Level.NeededPercent + "%", InkDim);
        PixelFont.Draw(c, 340, PanelTop + 3, "LEFT " + (w.Level.Count - w.Released), InkDim);
        int ticks = w.TicksLeft;
        PixelFont.Draw(c, 418, PanelTop + 3, FormatTime(ticks), ticks < 30 * World.TicksPerSecond && (Frame / 10) % 2 == 0 ? Bad : Warm);

        // once enough are home the finish button glows
        bool enoughHome = Screen == Screen.Playing && w.Won && !w.IsOver;
        for (int b = 0; b < BarWidths.Length; b++)
        {
            var (bx, bw) = BarButton(b);
            bool selected = b is >= FirstJob and <= LastJob && (int)SelectedSkill == b - FirstJob;
            bool on = (b == PauseButton && Paused) || (b == FastButton && Fast) || (b == FinishButton && AskingToFinish);
            bool glow = b == FinishButton && enoughHome && (Frame / 12) % 2 == 0;
            bool hover = _mouseY >= ButtonTop && _mouseX >= bx && _mouseX < bx + bw && Screen == Screen.Playing;
            c.FillRect(bx + 1, ButtonTop, bw - 2, ButtonHeight, selected || on || glow ? ButtonHi : ButtonBg);
            c.Rect(bx + 1, ButtonTop, bw - 2, ButtonHeight, selected || glow ? Accent : on ? Warm : hover ? InkDim : PanelEdge);
            int cx = bx + bw / 2;
            switch (b)
            {
                case 0:
                    PixelFont.DrawCentered(c, cx, ButtonTop + 5, "-", Ink, 2);
                    PixelFont.DrawCentered(c, cx, ButtonTop + 24, w.Level.Pace.ToString(), InkDim);
                    break;
                case 1:
                    PixelFont.DrawCentered(c, cx, ButtonTop + 5, "+", Ink, 2);
                    PixelFont.DrawCentered(c, cx, ButtonTop + 24, w.Pace.ToString(), Warm);
                    break;
                case >= FirstJob and <= LastJob:
                {
                    var s = (Skill)(b - FirstJob);
                    int left = w.SkillsLeft(s);
                    PixelFont.DrawCentered(c, cx, ButtonTop + 3, Skills.IsFree(s) ? Skills.Name(s) : left.ToString(), left > 0 ? Ink : InkDim);
                    Sprites.DrawIcon(c, cx - 6, ButtonTop + 12, s, left == 0);
                    PixelFont.DrawCentered(c, cx, ButtonTop + 27, ((int)s + 1).ToString(), selected ? Accent : InkDim);
                    break;
                }
                case PauseButton:
                    c.FillRect(cx - 5, ButtonTop + 10, 3, 12, Ink);
                    c.FillRect(cx + 2, ButtonTop + 10, 3, 12, Ink);
                    PixelFont.DrawCentered(c, cx, ButtonTop + 26, "PAUSE", InkDim);
                    break;
                case FastButton:
                    for (int k = 0; k < 2; k++)
                        for (int r = 0; r < 6; r++)
                        {
                            c.FillRect(cx - 7 + k * 7, ButtonTop + 9 + r, r + 1, 1, Ink);
                            c.FillRect(cx - 7 + k * 7, ButtonTop + 20 - r, r + 1, 1, Ink);
                        }
                    PixelFont.DrawCentered(c, cx, ButtonTop + 26, "FAST", InkDim);
                    break;
                case FinishButton:
                    // a little flag on a pole
                    c.FillRect(cx - 5, ButtonTop + 6, 2, 16, Ink);
                    for (int r = 0; r < 8; r++) c.FillRect(cx - 3, ButtonTop + 6 + r, 2 * (r < 4 ? r + 1 : 8 - r) + 1, 1, enoughHome ? Accent : Bad);
                    PixelFont.DrawCentered(c, cx, ButtonTop + 26, "FINISH", enoughHome ? Accent : InkDim);
                    break;
            }
        }
    }

    private void DrawResults(Canvas c)
    {
        var w = _world!;
        _renderer!.Draw(c, w, Frame);
        DrawPanel(c);
        c.BlendRect(40, 30, ScreenWidth - 80, 200, ShadowInk, 0.85);
        c.Rect(40, 30, ScreenWidth - 80, 200, _resultsWon ? Accent : Bad);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 44, _resultsWon ? "WELL DONE!" : "NOT QUITE...", _resultsWon ? Accent : Bad, 3, Canvas.Hex(0x000000));
        PixelFont.DrawCentered(c, ScreenWidth / 2, 84, $"YOU BROUGHT HOME {w.SavedCount} OF {w.Level.Count} ({_resultsPercent}%)", Ink);
        PixelFont.DrawCentered(c, ScreenWidth / 2, 96, $"YOU NEEDED {w.Level.Needed} ({w.Level.NeededPercent}%)", InkDim);
        string verdict = Verdict(w);
        int y = 120;
        foreach (var line in PixelFont.Wrap(verdict, ScreenWidth - 110))
        {
            PixelFont.DrawCentered(c, ScreenWidth / 2, y, line, Warm);
            y += 10;
        }
        for (int i = 0; i < Math.Min(w.SavedCount, 40); i++)
            Sprites.DrawBig(c, ScreenWidth / 2 - Math.Min(w.SavedCount, 40) * 4 + i * 8, 160, Frame / 4 + i, 1, false);
        DrawButton(c, ResultsRetryButton, "TRY AGAIN");
        if (!_testing) DrawButton(c, ResultsNextButton, "NEXT LEVEL", CanGoNext);
        DrawButton(c, ResultsMenuButton, _testing ? "BACK TO EDITOR" : "ALL LEVELS");
    }

    private string Verdict(World w)
    {
        if (!_resultsWon)
            return _testing ? "THAT WAS A TEST PLAY. NOTHING IS LOST."
                : w.EndedEarly ? "YOU ENDED THE TREK EARLY. HAVE ANOTHER GO!" : "SO CLOSE. HAVE ANOTHER GO!";
        if (_testing) return "YOUR LEVEL CAN BE WON. SAVE IT IN THE EDITOR TO KEEP IT.";
        if (w.SavedCount == w.Level.Count) return "EVERY SINGLE ONE MADE IT. PERFECT TREK!";
        if (Current is not { Trek: { } n }) return "THEY FOUND THEIR WAY THROUGH YOUR LEVEL!";
        if (!_book.Playable.Any(e => e.Trek > n)) return "THAT WAS THE LAST TREK. THE SPROUTLINGS THANK YOU!";
        return w.EndedEarly ? "YOU FINISHED EARLY WITH ENOUGH HOME. THE NEXT TREK IS OPEN." : "THE NEXT TREK IS NOW OPEN.";
    }

    private void DrawCursor(Canvas c)
    {
        if (_mouseX < 0 || _mouseY < 0) return;
        int x = _mouseX, y = _mouseY;
        if (Screen is Screen.Playing or Screen.Editor && y < PanelTop && _dialog is null)
        {
            int col = Ink;
            for (int i = 3; i <= 6; i++)
            {
                c.Set(x + i, y, col); c.Set(x - i, y, col);
                c.Set(x, y + i, col); c.Set(x, y - i, col);
            }
            c.Set(x, y, Warm);
            return;
        }
        string[] arrow =
        {
            "k.......",
            "kk......",
            "kwk.....",
            "kwwk....",
            "kwwwk...",
            "kwwwwk..",
            "kwwwwwk.",
            "kwwkkkk.",
            "kwk.....",
            "kk......",
        };
        c.Sprite(x, y, arrow, ch => ch == 'w' ? Ink : ShadowInk);
    }
}

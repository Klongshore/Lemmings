using System.Diagnostics;
using System.Runtime.InteropServices;
using SproutlingTrek.Core;
using SproutlingTrek.Core.Graphics;
using static SproutlingTrek.Native;

namespace SproutlingTrek;

internal static unsafe class Program
{
    private const string ClassName = "SproutlingTrekWindow";
    private const string Title = "Sproutling Trek";

    private static Game _game = null!;
    private static Canvas _canvas = null!;
    private static IntPtr _hwnd;
    private static WndProc? _wndProc; // kept alive so the GC doesn't collect it
    private static BITMAPINFOHEADER _bmi;
    private static bool _fullscreen;
    private static RECT _savedRect;
    private static IntPtr _savedStyle;
    private static IntPtr _arrow;

    // Where the 480x270 picture sits inside the window.
    private static int _ox, _oy, _dw = Game.ScreenWidth, _dh = Game.ScreenHeight;

    [STAThread]
    private static int Main()
    {
        try
        {
            return Run();
        }
        catch (Exception ex)
        {
            MessageBoxW(IntPtr.Zero, "Sproutling Trek hit a problem and has to close:\n\n" + ex.Message, Title, 0x10);
            return 1;
        }
    }

    private static int Run()
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
        catch (EntryPointNotFoundException) { SetProcessDPIAware(); }

        var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SproutlingTrek");
        var store = new FileProgressStore(Path.Combine(dataDir, "progress.txt"));
        var mixer = new Mixer();
        using var audio = new AudioOut(mixer);
        _game = new Game(Levels.All, store, mixer, new FileLevelStore(dataDir));
        _canvas = new Canvas(Game.ScreenWidth, Game.ScreenHeight);
        _bmi = new BITMAPINFOHEADER
        {
            biSize = (uint)sizeof(BITMAPINFOHEADER),
            biWidth = Game.ScreenWidth,
            biHeight = -Game.ScreenHeight, // top-down rows
            biPlanes = 1,
            biBitCount = 32,
            biCompression = 0,
        };

        CreateMainWindow();

        timeBeginPeriod(1);
        try
        {
            var clock = Stopwatch.StartNew();
            double last = 0;
            const double frame = 1.0 / 60;
            bool running = true;
            while (running)
            {
                while (PeekMessageW(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    if (msg.message == WM_QUIT)
                    {
                        running = false;
                        break;
                    }
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }
                if (!running) break;

                double now = clock.Elapsed.TotalSeconds;
                _game.Advance(now - last);
                last = now;

                if (_game.WantsQuit)
                {
                    DestroyWindow(_hwnd);
                    continue;
                }

                if (IsIconic(_hwnd))
                {
                    Thread.Sleep(50);
                    continue;
                }

                _game.Render(_canvas);
                var hdc = GetDC(_hwnd);
                Present(hdc);
                ReleaseDC(_hwnd, hdc);

                double spare = frame - (clock.Elapsed.TotalSeconds - now);
                if (spare > 0.002) Thread.Sleep((int)(spare * 1000));
            }
        }
        finally
        {
            timeEndPeriod(1);
        }
        return 0;
    }

    private static void CreateMainWindow()
    {
        var instance = GetModuleHandleW(IntPtr.Zero);
        _wndProc = WindowProc;
        _arrow = LoadCursorW(IntPtr.Zero, new IntPtr(IDC_ARROW));
        var classNamePtr = Marshal.StringToHGlobalUni(ClassName);
        var icon = MakeIcon(32);
        var iconSmall = MakeIcon(16);
        var wc = new WNDCLASSEXW
        {
            cbSize = (uint)sizeof(WNDCLASSEXW),
            style = 0x0003, // CS_HREDRAW | CS_VREDRAW
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = instance,
            hIcon = icon,
            hIconSm = iconSmall,
            hCursor = _arrow,
            lpszClassName = classNamePtr,
        };
        if (RegisterClassExW(ref wc) == 0)
            throw new InvalidOperationException("Could not register the window class (error " + Marshal.GetLastWin32Error() + ").");

        // Pick the biggest whole-number zoom that fits comfortably on screen.
        int sw = GetSystemMetrics(SM_CXSCREEN), sh = GetSystemMetrics(SM_CYSCREEN);
        int zoom = 2;
        while (Game.ScreenWidth * (zoom + 1) <= sw * 0.85 && Game.ScreenHeight * (zoom + 1) <= sh * 0.85) zoom++;
        var r = new RECT { Left = 0, Top = 0, Right = Game.ScreenWidth * zoom, Bottom = Game.ScreenHeight * zoom };
        AdjustWindowRectEx(ref r, WS_OVERLAPPEDWINDOW, false, 0);
        int x = Math.Max(0, (sw - r.Width) / 2), y = Math.Max(0, (sh - r.Height) / 2);

        _hwnd = CreateWindowExW(0, ClassName, Title, WS_OVERLAPPEDWINDOW, x, y, r.Width, r.Height,
            IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException("Could not create the game window (error " + Marshal.GetLastWin32Error() + ").");
        ShowWindow(_hwnd, SW_SHOW);
        UpdateWindow(_hwnd);
        UpdateLayout();
    }

    private static IntPtr MakeIcon(int size)
    {
        var png = PngEncoder.Encode(PngEncoder.IconCanvas(size));
        fixed (byte* p = png)
            return CreateIconFromResourceEx(p, (uint)png.Length, true, 0x00030000, size, size, 0);
    }

    private static void UpdateLayout()
    {
        GetClientRect(_hwnd, out var rc);
        int cw = Math.Max(1, rc.Width), ch = Math.Max(1, rc.Height);
        double fit = Math.Min(cw / (double)Game.ScreenWidth, ch / (double)Game.ScreenHeight);
        double scale = fit >= 1 ? Math.Floor(fit) : fit; // whole-number zoom keeps pixels crisp
        _dw = Math.Max(1, (int)(Game.ScreenWidth * scale));
        _dh = Math.Max(1, (int)(Game.ScreenHeight * scale));
        _ox = (cw - _dw) / 2;
        _oy = (ch - _dh) / 2;
    }

    private static void Present(IntPtr hdc)
    {
        GetClientRect(_hwnd, out var rc);
        // black bars around the picture
        if (_oy > 0)
        {
            PatBlt(hdc, 0, 0, rc.Width, _oy, BLACKNESS);
            PatBlt(hdc, 0, _oy + _dh, rc.Width, rc.Height - _oy - _dh, BLACKNESS);
        }
        if (_ox > 0)
        {
            PatBlt(hdc, 0, 0, _ox, rc.Height, BLACKNESS);
            PatBlt(hdc, _ox + _dw, 0, rc.Width - _ox - _dw, rc.Height, BLACKNESS);
        }
        SetStretchBltMode(hdc, COLORONCOLOR);
        fixed (int* bits = _canvas.Pixels)
            StretchDIBits(hdc, _ox, _oy, _dw, _dh, 0, 0, Game.ScreenWidth, Game.ScreenHeight, bits, ref _bmi, 0, SRCCOPY);
    }

    private static (int X, int Y) ToGame(IntPtr lParam)
    {
        int mx = (short)((long)lParam & 0xFFFF);
        int my = (short)(((long)lParam >> 16) & 0xFFFF);
        return ((mx - _ox) * Game.ScreenWidth / _dw, (my - _oy) * Game.ScreenHeight / _dh);
    }

    private static void ToggleFullscreen()
    {
        if (!_fullscreen)
        {
            _savedStyle = GetWindowLongPtr(_hwnd, GWL_STYLE);
            GetWindowRect(_hwnd, out _savedRect);
            var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            GetMonitorInfoW(MonitorFromWindow(_hwnd, MONITOR_DEFAULTTONEAREST), ref mi);
            SetWindowLongPtr(_hwnd, GWL_STYLE, new IntPtr(unchecked((int)(WS_POPUP | WS_VISIBLE))));
            SetWindowPos(_hwnd, IntPtr.Zero, mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Width, mi.rcMonitor.Height,
                SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
            _fullscreen = true;
        }
        else
        {
            SetWindowLongPtr(_hwnd, GWL_STYLE, _savedStyle);
            SetWindowPos(_hwnd, IntPtr.Zero, _savedRect.Left, _savedRect.Top, _savedRect.Width, _savedRect.Height,
                SWP_NOZORDER | SWP_NOOWNERZORDER | SWP_FRAMECHANGED);
            _fullscreen = false;
        }
        UpdateLayout();
    }

    private static GameKey? MapKey(int vk) => vk switch
    {
        0x0D => GameKey.Enter,
        0x1B => GameKey.Escape,
        0x20 or 0x50 or 0x13 => GameKey.Pause,      // Space, P, Pause
        0x46 => GameKey.Fast,                        // F
        0x6B or 0xBB => GameKey.PaceUp,              // numpad + and =/+
        0x6D or 0xBD => GameKey.PaceDown,            // numpad - and -
        0x52 => GameKey.Restart,                     // R
        0x4E => GameKey.End,                         // N
        0x48 or 0x70 => GameKey.Help,                // H, F1
        0x53 => GameKey.ToggleSound,                 // S
        0x4D => GameKey.ToggleMusic,                 // M
        >= 0x31 and <= 0x39 => GameKey.Skill1 + (vk - 0x31),
        >= 0x61 and <= 0x69 => GameKey.Skill1 + (vk - 0x61),
        0x27 or 0x44 or 0x09 => GameKey.NextSkill,   // Right, D, Tab
        0x25 or 0x41 => GameKey.PrevSkill,           // Left, A
        _ => null,
    };

    /// <summary>With Ctrl held down only the editor's shortcuts count.</summary>
    private static GameKey? MapControlKey(int vk) => vk switch
    {
        0x5A => GameKey.Undo,                        // Z
        0x59 => GameKey.Redo,                        // Y
        0x53 => GameKey.Save,                        // S
        _ => null,
    };

    /// <summary>While a name or tip is typed. The letters themselves come as WM_CHAR.</summary>
    private static GameKey? MapTypingKey(int vk) => vk switch
    {
        0x0D or 0x09 => GameKey.Enter,
        0x1B => GameKey.Escape,
        0x25 => GameKey.TextLeft,
        0x27 => GameKey.TextRight,
        0x24 => GameKey.TextHome,
        0x23 => GameKey.TextEnd,
        0x2E => GameKey.TextDelete,
        _ => null,
    };

    private static bool IsDown(int vk) => GetKeyState(vk) < 0;

    private static IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            switch (msg)
            {
                case WM_CLOSE:
                    if (_game is null || _game.RequestClose()) break;
                    if (IsIconic(hWnd)) ShowWindow(hWnd, SW_RESTORE); // so the question can be seen
                    return IntPtr.Zero;
                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
                case WM_SIZE:
                    if (_hwnd != IntPtr.Zero) UpdateLayout();
                    return IntPtr.Zero;
                case WM_ERASEBKGND:
                    return new IntPtr(1);
                case WM_PAINT:
                {
                    var hdc = BeginPaint(hWnd, out var ps);
                    if (_canvas != null && _hwnd != IntPtr.Zero)
                    {
                        _game.Render(_canvas);
                        Present(hdc);
                    }
                    EndPaint(hWnd, ref ps);
                    return IntPtr.Zero;
                }
                case WM_ACTIVATEAPP:
                    if (wParam == IntPtr.Zero) _game?.PauseIfPlaying();
                    return IntPtr.Zero;
                case WM_SETCURSOR:
                    if (((long)lParam & 0xFFFF) == HTCLIENT)
                    {
                        SetCursor(IntPtr.Zero); // the game draws its own pointer
                        return new IntPtr(1);
                    }
                    break;
                case WM_GETMINMAXINFO:
                {
                    var mmi = (MINMAXINFO*)lParam;
                    mmi->ptMinTrackSize.X = Game.ScreenWidth + 40;
                    mmi->ptMinTrackSize.Y = Game.ScreenHeight + 60;
                    return IntPtr.Zero;
                }
                case WM_MOUSEMOVE:
                {
                    var (x, y) = ToGame(lParam);
                    _game.MouseMove(x, y);
                    return IntPtr.Zero;
                }
                case WM_LBUTTONDOWN:
                case WM_RBUTTONDOWN:
                {
                    var (x, y) = ToGame(lParam);
                    SetCapture(hWnd); // keep hearing from the mouse while it draws past the window's edge
                    _game.MouseDown(x, y, msg == WM_RBUTTONDOWN);
                    return IntPtr.Zero;
                }
                case WM_LBUTTONUP:
                case WM_RBUTTONUP:
                {
                    var (x, y) = ToGame(lParam);
                    _game.MouseUp(x, y);
                    ReleaseCapture();
                    return IntPtr.Zero;
                }
                case WM_CAPTURECHANGED:
                    if (lParam != hWnd) _game?.LetGo();
                    return IntPtr.Zero;
                case WM_CHAR:
                    _game.TextInput((char)(ushort)(long)wParam);
                    return IntPtr.Zero;
                case WM_MOUSEWHEEL:
                    _game.Wheel((short)(((long)wParam >> 16) & 0xFFFF) / 120);
                    return IntPtr.Zero;
                case WM_SYSKEYDOWN:
                    if ((int)wParam == 0x0D) // Alt+Enter
                    {
                        ToggleFullscreen();
                        return IntPtr.Zero;
                    }
                    break;
                case WM_KEYDOWN:
                {
                    int vk = (int)wParam;
                    bool repeat = ((long)lParam & 0x40000000) != 0;
                    if (vk == 0x7A) { if (!repeat) ToggleFullscreen(); return IntPtr.Zero; } // F11
                    if (vk == 0x1B && _fullscreen && !repeat && !_game.KeepsEscape) { ToggleFullscreen(); return IntPtr.Zero; }
                    // AltGr counts as Ctrl and Alt together, and types letters on some keyboards
                    bool control = IsDown(VK_CONTROL) && !IsDown(VK_MENU);
                    var key = _game.IsTyping ? MapTypingKey(vk) : control ? MapControlKey(vk) : MapKey(vk);
                    bool mayRepeat = key is GameKey.PaceUp or GameKey.PaceDown or GameKey.Undo or GameKey.Redo
                        or GameKey.TextLeft or GameKey.TextRight or GameKey.TextDelete;
                    if (key is { } k && (!repeat || mayRepeat)) _game.KeyDown(k);
                    return IntPtr.Zero;
                }
            }
        }
        catch (Exception ex)
        {
            MessageBoxW(hWnd, "Sproutling Trek hit a problem:\n\n" + ex.Message, Title, 0x10);
            DestroyWindow(hWnd);
        }
        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }
}

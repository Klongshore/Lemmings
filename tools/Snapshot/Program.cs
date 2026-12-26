using SproutlingTrek.Core;
using SproutlingTrek.Core.Graphics;

// Renders screens of the game to PNG files so they can be looked at without Windows.
// Usage: Snapshot <outDir> [scale] [ticks]
var outDir = args.Length > 0 ? args[0] : "snap";
int scale = args.Length > 1 ? int.Parse(args[1]) : 2;
int ticks = args.Length > 2 ? int.Parse(args[2]) : 160;
Directory.CreateDirectory(outDir);
var canvas = new Canvas(Game.ScreenWidth, Game.ScreenHeight);

void Save(string name) => File.WriteAllBytes(Path.Combine(outDir, name + ".png"), PngEncoder.Encode(canvas, scale));

var progress = new MemoryProgressStore();
progress.Load().Unlocked = Levels.All.Count;
var game = new Game(Levels.All, progress, new SilentSound());
game.Advance(0.2);
game.MouseMove(300, 200);
game.Render(canvas); Save("00-title");
game.KeyDown(GameKey.Help); game.Render(canvas); Save("01-help");
game.KeyDown(GameKey.Enter); game.KeyDown(GameKey.Enter); game.Render(canvas); Save("02-levels");

for (int i = 0; i < Levels.All.Count; i++)
{
    game.StartLevel(i);
    game.Render(canvas); Save($"L{i + 1:00}-a-intro");
    game.KeyDown(GameKey.Enter);
    for (int t = 0; t < ticks; t++) game.StepOnce();
    var w = game.World!;
    var first = w.Walkers.FirstOrDefault(x => x.IsActive);
    if (first != null) game.MouseMove(first.X, first.Y - 4);
    game.Render(canvas); Save($"L{i + 1:00}-b-play");
}

// ---- The puff, frame by frame, then the finish question and the "only halters left" banner --------
game.StartLevel(0);
game.KeyDown(GameKey.Enter);
for (int t = 0; t < 200; t++) game.StepOnce();
var puffed = game.World!.Walkers[1];
game.KeyDown(GameKey.Skill9);
game.MouseMove(puffed.X, puffed.Y - 4);
game.Render(canvas); Save("P0-aim");
game.MouseDown(puffed.X, puffed.Y - 4, false);
game.MouseMove(20, 20);
int step = 0;
foreach (int at in new[] { 8, 20, 26, 30, 38, 50, 66, 100 })
{
    for (; step < at; step++) game.StepOnce();
    game.Render(canvas); Save($"P{at:000}");
}
game.KeyDown(GameKey.End);
game.MouseMove(170, 136);
game.Render(canvas); Save("Q1-finish-not-enough");
game.KeyDown(GameKey.Escape);
while (!game.World.Won) game.StepOnce();
game.Render(canvas); Save("Q2-enough-home");
game.KeyDown(GameKey.End);
game.Render(canvas); Save("Q3-finish-enough");
game.KeyDown(GameKey.End);
game.Render(canvas); Save("Q4-results");

game.StartLevel(6);
game.KeyDown(GameKey.Enter);
Walker? halter = null;
while (game.World!.HaltersOnlyTicksLeft is null)
{
    game.StepOnce();
    if (halter is null && game.World!.Walkers.FirstOrDefault(x => x.State == WalkerState.Walking && x.X <= 200) is { } h && game.World.TryAssign(h, Skill.Halt)) halter = h;
}
game.KeyDown(GameKey.Skill8);
game.MouseMove(halter!.X, halter.Y - 4);
for (int i = 0; i < 24; i++) game.Advance(0.25); // let the "enough are home" note fade
game.Render(canvas); Save("H1-only-halters");

// ---- The three treks that need a halter for a while, caught in the middle of being solved ----------
void Solve(int level, string name, Func<Walker, bool> holdAt, Action<World, Walker> work, Func<World, bool> shoot)
{
    game.StartLevel(level);
    game.KeyDown(GameKey.Enter);
    bool held = false;
    game.MouseMove(-1, -1);
    while (game.Screen == Screen.Playing && !shoot(game.World!))
    {
        game.StepOnce();
        var ws = game.World!.Walkers;
        if (ws.Count > 0) work(game.World, ws[0]);
        if (!held && ws.Count > 1 && ws[1].State == WalkerState.Walking && holdAt(ws[1])) held = game.World.TryAssign(ws[1], Skill.Halt);
    }
    game.Render(canvas); Save(name);
}
Solve(10, "S11", w => w.X >= 180, (world, w) => { if (w.X == 257) world.TryAssign(w, Skill.Plank); }, w => w.Tick > 420);
Solve(11, "S12", w => w.X >= 340, (world, w) =>
{
    world.TryAssign(w, Skill.Glide);
    if (w.Dir < 0 && w.Y > 150 && w.X == 410) world.TryAssign(w, Skill.Plank);
}, w => w.Walkers.Count > 0 && w.Walkers[0].State == WalkerState.Shrugging);
Solve(12, "S13", w => w.X >= 82, (world, w) =>
{
    if (w.X == 90) world.TryAssign(w, Skill.Tunnel);
    if (w.X == 228 || w.State == WalkerState.Shrugging) world.TryAssign(w, Skill.Plank);
}, w => w.Walkers.Count > 0 && w.Walkers[0].X > 262);

// ---- Adding, changing and removing levels, by mouse as a player would -------------------------------
void Click(int x, int y) { game.MouseDown(x, y, false); game.MouseUp(x, y); }
void DragTo(params (int X, int Y)[] path)
{
    game.MouseDown(path[0].X, path[0].Y, false);
    foreach (var (x, y) in path.Skip(1)) game.MouseMove(x, y);
    game.MouseUp(path[^1].X, path[^1].Y);
}
void Shoot(string name, int x = -1, int y = -1) { game.MouseMove(x, y); game.Render(canvas); Save(name); }
void Wait() { for (int i = 0; i < 30; i++) game.Advance(0.25); }

game.KeyDown(GameKey.Escape); game.KeyDown(GameKey.Escape);
game.OpenWorkshop();
Shoot("W1-list");
Click(95, 255); // new level
Shoot("E1-new", 200, 100);
DragTo((250, 150), (300, 140), (330, 120), (360, 135), (380, 158));       // a hill
Click(80, 241); Click(340, 241); DragTo((180, 60), (260, 72));             // a stone shelf
Click(132, 241); Click(300, 241); DragTo((120, 164), (150, 166));          // a pond
Click(186, 241); DragTo((205, 157), (225, 157));                           // thorns
Shoot("E2-drawn", 100, 80);
Click(340, 241); game.MouseDown(30, 30, false); Shoot("E3-box", 110, 70); game.MouseUp(110, 70);
game.KeyDown(GameKey.Undo);
Click(28, 259); Shoot("E4-pod", 220, 40); Click(220, 40);
Click(80, 259); Shoot("E5-door", 440, 60);
Click(28, 259); Shoot("E6-hint", 270, 259);
Click(270, 259); Shoot("S1-setup", 420, 230);
Click(100, 38); for (int i = 0; i < 20; i++) game.KeyDown(GameKey.TextRight);
for (int i = 0; i < 20; i++) game.TextInput('\b');
foreach (char ch in "Thorny Hop") game.TextInput(ch);
Click(100, 60);
foreach (char ch in "They land on the stone shelf first. Give the first one PLANK at the edge, or they walk straight into the thorns below. The hill can be climbed or dug, so pick the job you have left.") game.TextInput(ch);
Shoot("S2-typed", 420, 230);
Click(240, 250);
game.KeyDown(GameKey.Help); Shoot("E7-help"); game.KeyDown(GameKey.Enter);
Click(456, 259); Shoot("E8-leave", 150, 160);
game.KeyDown(GameKey.Escape);
Click(348, 259); for (int i = 0; i < 120; i++) game.StepOnce(); Shoot("T1-test", 300, 100);
game.KeyDown(GameKey.End); game.KeyDown(GameKey.End); Shoot("T2-test-results", 20, 20);
game.KeyDown(GameKey.Escape);
Click(80, 259); game.MouseDown(500, 0, false); Click(216, 241); Click(300, 241);
for (int i = 0; i < 6; i++) game.Wheel(1);
DragTo((400, 170), (440, 190)); Shoot("E9-problem", 20, 60);
Click(398, 259); Shoot("E10-save-unfinished", 20, 20); Click(180, 0); game.KeyDown(GameKey.Enter);
Shoot("E11-saved", 20, 60); game.KeyDown(GameKey.Escape);
Wait(); Shoot("W2-own");
Click(195, 255); Shoot("W3-copied"); Wait();
Click(255, 255); Shoot("W4-remove-own", 180, 160); game.KeyDown(GameKey.Escape);
Click(60, 60); Click(255, 255); game.KeyDown(GameKey.Enter); Shoot("W5-remove-trek", 180, 160);
Click(180, 148); Shoot("W6-removed"); Wait(); Shoot("W7-removed-chosen");
Click(180, 60); game.KeyDown(GameKey.Enter); DragTo((200, 60), (210, 60)); game.KeyDown(GameKey.Save); game.KeyDown(GameKey.Escape); Wait();
Shoot("W8-changed");
Click(320, 255); Shoot("W9-original", 180, 160); game.KeyDown(GameKey.Escape);
for (int i = 0; i < 8; i++) Click(195, 255);
Wait(); Shoot("W10-page-two");
game.KeyDown(GameKey.Escape); Shoot("W11-select-page-two"); game.Wheel(1); Shoot("W12-select-page-one");
game.KeyDown(GameKey.Escape); game.Wheel(-1); game.KeyDown(GameKey.Enter); game.StartLevel(game.Book.Playable.Count - 1); Shoot("W13-own-intro");

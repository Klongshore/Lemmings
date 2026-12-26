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

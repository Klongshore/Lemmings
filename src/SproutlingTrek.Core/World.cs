namespace SproutlingTrek.Core;

public enum LossKind
{
    Splat,
    Drowned,
    FellOut,
    TimeUp,
    WentToSeed,
}

/// <summary>Where and when a Sproutling burst into seeds. Only for show: it changes nothing in the level.</summary>
public readonly record struct SeedBurst(int X, int Y, int Tick, int WalkerId);

/// <summary>Things the simulation reports so the host can play sounds.</summary>
public interface IGameEvents
{
    void Released(Walker w);
    void Assigned(Walker w, Skill skill);
    void Saved(Walker w);
    void Lost(Walker w, LossKind kind);
    void PlanksRunningLow(Walker w);
}

/// <summary>A no-op event sink.</summary>
public sealed class NullGameEvents : IGameEvents
{
    public static readonly NullGameEvents Instance = new();
    public void Released(Walker w) { }
    public void Assigned(Walker w, Skill skill) { }
    public void Saved(Walker w) { }
    public void Lost(Walker w, LossKind kind) { }
    public void PlanksRunningLow(Walker w) { }
}

/// <summary>
/// The running simulation of one level. Advance it with <see cref="Step"/> at <see cref="TicksPerSecond"/>.
/// </summary>
public sealed class World
{
    public const int PlayWidth = 480;
    public const int PlayHeight = 220;
    public const int TicksPerSecond = 20;

    public const int StepUpHeight = 6;
    public const int StepDownDepth = 3;
    public const int FallSpeed = 3;
    public const int SplatDistance = 62;
    public const int GlideOpenDistance = 10;
    public const int PlanksPerJob = 12;
    public const int PlankEveryTicks = 6;
    public const int BurrowEveryTicks = 5;
    public const int TunnelEveryTicks = 3;
    public const int SlopeEveryTicks = 7;
    public const int BodyHeight = 9;
    public const int HaltReach = 3;
    public const int EntranceOpenTicks = 30;
    /// <summary>How long a Sproutling puffs up before it bursts.</summary>
    public const int SeedingTicks = 24;
    /// <summary>How long the trek stays open after a burst, so the last one can be seen.</summary>
    public const int BurstShowTicks = 36;
    /// <summary>How long the player has to wake the halters once nobody else is left.</summary>
    public const int HaltersOnlyTicks = 20 * TicksPerSecond;

    private readonly IGameEvents _events;
    private readonly List<Walker> _walkers = new();
    private readonly int[] _skillsLeft = new int[Skills.All.Length];
    private readonly List<SeedBurst> _bursts = new();
    private int _nextReleaseTick;
    private int _haltersOnlyFor;

    public World(LevelDef level, IGameEvents? events = null)
    {
        Level = level;
        Terrain = level.CreateTerrain();
        _events = events ?? NullGameEvents.Instance;
        foreach (var kv in level.SkillCounts) _skillsLeft[(int)kv.Key] = kv.Value;
        Pace = Math.Clamp(level.Pace, 1, 99);
        TicksLeft = level.TimeSeconds * TicksPerSecond;
        _nextReleaseTick = EntranceOpenTicks;
    }

    public LevelDef Level { get; }
    public Terrain Terrain { get; }
    public IReadOnlyList<Walker> Walkers => _walkers;
    public IReadOnlyList<SeedBurst> Bursts => _bursts;
    public int Tick { get; private set; }
    public int TicksLeft { get; private set; }
    public int Released { get; private set; }
    public int SavedCount { get; private set; }
    public int LostCount { get; private set; }
    public int Pace { get; private set; }
    public bool IsOver { get; private set; }
    public bool EndedEarly { get; private set; }

    public int Out => _walkers.Count(w => w.IsActive);
    /// <summary>How many of a job are left. The free ones never run out.</summary>
    public int SkillsLeft(Skill s) => Skills.IsFree(s) ? int.MaxValue : _skillsLeft[(int)s];

    /// <summary>Everyone home, counting those already stepping through the door.</summary>
    public int HomeNow => SavedCount + _walkers.Count(w => w.State == WalkerState.Exiting);

    /// <summary>
    /// When only halters are left the trek ends by itself after a while. This is how many ticks remain, or null.
    /// </summary>
    public int? HaltersOnlyTicksLeft => !IsOver && _haltersOnlyFor > 0 ? HaltersOnlyTicks - _haltersOnlyFor : null;

    public bool Won => SavedCount >= Level.Needed;

    /// <summary>Ticks between two releases at the current pace.</summary>
    public int ReleaseInterval => 4 + (100 - Pace);

    public void ChangePace(int delta) => Pace = Math.Clamp(Pace + delta, Math.Clamp(Level.Pace, 1, 99), 99);

    /// <summary>Ends the level now. Those home or in the doorway count as saved, everyone else as lost.</summary>
    public void EndNow()
    {
        if (IsOver) return;
        EndedEarly = true;
        Finish();
    }

    private void Finish()
    {
        foreach (var w in _walkers.Where(w => w.IsActive))
        {
            if (w.State == WalkerState.Exiting)
            {
                Save(w);
                continue;
            }
            w.SetState(WalkerState.Lost);
            LostCount++;
        }
        LostCount += Level.Count - Released;
        IsOver = true;
    }

    public void Step()
    {
        if (IsOver) return;
        Tick++;
        TicksLeft--;

        if (Released < Level.Count && Tick >= _nextReleaseTick)
        {
            var (ex, ey) = Level.Entrance;
            var w = new Walker(Released, ex, ey, Level.EntranceDir);
            _walkers.Add(w);
            Released++;
            _nextReleaseTick = Tick + ReleaseInterval;
            _events.Released(w);
        }

        foreach (var w in _walkers)
        {
            if (!w.IsActive) continue;
            w.Age++;
            w.StateTicks++;
            StepWalker(w);
        }

        if (TicksLeft <= 0)
        {
            foreach (var w in _walkers.Where(w => w.IsActive && !w.IsDying && w.State != WalkerState.Exiting))
                _events.Lost(w, LossKind.TimeUp);
            Finish();
            return;
        }

        CheckNobodyLeft();
    }

    /// <summary>
    /// Ends the trek once nobody is left. If halters remain, the player first gets a while to wake them.
    /// </summary>
    private void CheckNobodyLeft()
    {
        bool stillGoing = Released < Level.Count || _walkers.Any(w => w.IsStillTrekking);
        if (stillGoing)
        {
            _haltersOnlyFor = 0;
            return;
        }
        if (_bursts.Count > 0 && Tick - _bursts[^1].Tick < BurstShowTicks) return;
        if (_walkers.Any(w => w.State == WalkerState.Halting) && ++_haltersOnlyFor < HaltersOnlyTicks) return;
        Finish();
    }

    // ---- Skill assignment ---------------------------------------------------------

    public bool CanAssign(Walker w, Skill s)
    {
        if (SkillsLeft(s) <= 0) return false;
        if (!w.IsActive || w.IsDying || w.State is WalkerState.Exiting) return false;
        switch (s)
        {
            case Skill.Puff: return true;
            case Skill.Wake: return w.State == WalkerState.Halting;
            case Skill.Glide: return !w.CanGlide;
            case Skill.Cling: return !w.CanCling;
        }
        if (w.State == WalkerState.Halting) return false;
        bool grounded = w.State is WalkerState.Walking or WalkerState.Planking or WalkerState.Shrugging
            or WalkerState.Burrowing or WalkerState.Tunneling or WalkerState.Sloping;
        if (!grounded) return false;
        return s switch
        {
            Skill.Halt => true,
            Skill.Plank => w.State != WalkerState.Planking || w.PlanksLeft <= 3,
            Skill.Burrow => w.State != WalkerState.Burrowing,
            Skill.Tunnel => w.State != WalkerState.Tunneling,
            Skill.Slope => w.State != WalkerState.Sloping,
            _ => false,
        };
    }

    public bool TryAssign(Walker w, Skill s)
    {
        if (!CanAssign(w, s)) return false;
        if (!Skills.IsFree(s)) _skillsLeft[(int)s]--;
        switch (s)
        {
            case Skill.Glide: w.CanGlide = true; break;
            case Skill.Cling: w.CanCling = true; break;
            case Skill.Halt: w.SetState(WalkerState.Halting); break;
            case Skill.Plank: w.SetState(WalkerState.Planking); w.PlanksLeft = PlanksPerJob; break;
            case Skill.Burrow: w.SetState(WalkerState.Burrowing); break;
            case Skill.Tunnel: w.SetState(WalkerState.Tunneling); break;
            case Skill.Slope: w.SetState(WalkerState.Sloping); break;
            case Skill.Wake: w.SetState(WalkerState.Walking); break;
            case Skill.Puff: w.SetState(WalkerState.Seeding); break;
        }
        _events.Assigned(w, s);
        return true;
    }

    /// <summary>
    /// The walker under a point, preferring ones the given skill can be given to.
    /// </summary>
    public Walker? WalkerAt(int px, int py, Skill? preferFor = null)
    {
        Walker? best = null;
        int bestScore = int.MaxValue;
        foreach (var w in _walkers)
        {
            if (!w.IsActive || w.State == WalkerState.Exiting) continue;
            if (px < w.X - 4 || px > w.X + 4 || py < w.Y - 11 || py > w.Y + 2) continue;
            int d = Math.Abs(px - w.X) * 2 + Math.Abs(py - (w.Y - 4));
            if (preferFor is { } s && !CanAssign(w, s)) d += 1000;
            if (d < bestScore)
            {
                bestScore = d;
                best = w;
            }
        }
        return best;
    }

    public int WalkersAt(int px, int py) =>
        _walkers.Count(w => w.IsActive && w.State != WalkerState.Exiting &&
                            px >= w.X - 4 && px <= w.X + 4 && py >= w.Y - 11 && py <= w.Y + 2);

    // ---- Per-walker behaviour -----------------------------------------------------------

    private bool Solid(int x, int y) => Terrain.IsSolid(x, y);

    private void StepWalker(Walker w)
    {
        switch (w.State)
        {
            case WalkerState.Falling: StepFall(w); break;
            case WalkerState.Walking: StepWalk(w); break;
            case WalkerState.Climbing: StepClimb(w); break;
            case WalkerState.ClimbingOver: StepClimbOver(w); break;
            case WalkerState.Halting: StepHalt(w); break;
            case WalkerState.Planking: StepPlank(w); break;
            case WalkerState.Shrugging:
                if (w.StateTicks >= 10) w.SetState(WalkerState.Walking);
                break;
            case WalkerState.Burrowing: StepBurrow(w); break;
            case WalkerState.Tunneling: StepTunnel(w); break;
            case WalkerState.Sloping: StepSlope(w); break;
            case WalkerState.Splatting:
            case WalkerState.Drowning:
                if (w.StateTicks >= 16) Lose(w, w.State == WalkerState.Splatting ? LossKind.Splat : LossKind.Drowned, silent: true);
                break;
            case WalkerState.Seeding: StepSeed(w); break;
            case WalkerState.Exiting:
                if (w.StateTicks >= 10) Save(w);
                break;
        }

        if (w.State is WalkerState.Walking or WalkerState.Falling or WalkerState.Shrugging)
            CheckExit(w);
    }

    private void CheckExit(Walker w)
    {
        var (ex, ey) = Level.Exit;
        if (Math.Abs(w.X - ex) <= 3 && w.Y >= ey - 6 && w.Y <= ey + 1)
        {
            w.X = ex;
            w.Y = ey;
            w.SetState(WalkerState.Exiting);
        }
    }

    private void Save(Walker w)
    {
        w.SetState(WalkerState.Saved);
        SavedCount++;
        _events.Saved(w);
    }

    private void Lose(Walker w, LossKind kind, bool silent = false)
    {
        w.SetState(WalkerState.Lost);
        LostCount++;
        if (!silent) _events.Lost(w, kind);
    }

    private void StartDying(Walker w, WalkerState dying, LossKind kind)
    {
        w.SetState(dying);
        _events.Lost(w, kind);
    }

    private void StartFalling(Walker w)
    {
        w.SetState(WalkerState.Falling);
        w.FallDistance = 0;
    }

    private bool CheckHazard(Walker w)
    {
        if (w.Y >= Terrain.Height)
        {
            Lose(w, LossKind.FellOut);
            return true;
        }
        if (Terrain.IsDeadly(w.X, w.Y))
        {
            StartDying(w, WalkerState.Drowning, LossKind.Drowned);
            return true;
        }
        return false;
    }

    private void StepFall(Walker w)
    {
        int speed = w.IsGlidingOpen ? 1 : FallSpeed;
        for (int i = 0; i < speed; i++)
        {
            if (Solid(w.X, w.Y + 1))
            {
                if (!w.CanGlide && w.FallDistance > SplatDistance)
                    StartDying(w, WalkerState.Splatting, LossKind.Splat);
                else
                    w.SetState(WalkerState.Walking);
                return;
            }
            w.Y++;
            w.FallDistance++;
            if (CheckHazard(w)) return;
        }
    }

    /// <summary>Is there a halter that stops this walker from moving to column nx?</summary>
    private bool HalterBlocks(Walker w, int nx)
    {
        foreach (var h in _walkers)
        {
            if (h == w || h.State != WalkerState.Halting) continue;
            if (Math.Abs(h.Y - w.Y) > 8) continue;
            if (w.Dir > 0 && w.X < h.X - HaltReach + 1 && nx >= h.X - HaltReach) return true;
            if (w.Dir < 0 && w.X > h.X + HaltReach - 1 && nx <= h.X + HaltReach) return true;
        }
        return false;
    }

    private void Turn(Walker w) => w.Dir = -w.Dir;

    private void StepWalk(Walker w)
    {
        int nx = w.X + w.Dir;
        if (HalterBlocks(w, nx))
        {
            Turn(w);
            return;
        }

        if (Solid(nx, w.Y))
        {
            int h = 0;
            while (h <= StepUpHeight && Solid(nx, w.Y - h)) h++;
            if (h <= StepUpHeight && !Solid(nx, w.Y - h - BodyHeight + 2))
            {
                w.X = nx;
                w.Y -= h;
            }
            else if (w.CanCling && nx >= 0 && nx < Terrain.Width)
            {
                w.SetState(WalkerState.Climbing);
            }
            else
            {
                Turn(w);
            }
            return;
        }

        w.X = nx;
        if (CheckHazard(w)) return;
        int d = 0;
        while (d <= StepDownDepth && !Solid(w.X, w.Y + 1 + d)) d++;
        if (d == 0) return;
        if (d <= StepDownDepth)
        {
            w.Y += d;
            CheckHazard(w);
        }
        else
        {
            StartFalling(w);
        }
    }

    private void StepClimb(Walker w)
    {
        int wallX = w.X + w.Dir;
        if (w.StateTicks % 2 == 1) return; // climb at half speed

        // Bumped our head? Let go and fall back.
        if (Solid(w.X, w.Y - BodyHeight) || w.Y - BodyHeight < 0)
        {
            Turn(w);
            w.X += w.Dir;
            StartFalling(w);
            return;
        }

        w.Y--;
        if (!Solid(wallX, w.Y))
        {
            // Reached the top of the wall.
            w.SetState(WalkerState.ClimbingOver);
        }
    }

    private void StepClimbOver(Walker w)
    {
        if (w.StateTicks < 4) return;
        w.X += w.Dir;
        w.SetState(WalkerState.Walking);
        if (!Solid(w.X, w.Y + 1)) StartFalling(w);
    }

    private void StepHalt(Walker w)
    {
        if (!Solid(w.X, w.Y + 1)) StartFalling(w);
    }

    /// <summary>Puffs up, drifting down if there is no ground, then bursts. The ground is left as it was.</summary>
    private void StepSeed(Walker w)
    {
        if (!Solid(w.X, w.Y + 1))
        {
            w.Y++;
            if (CheckHazard(w)) return;
        }
        if (w.StateTicks < SeedingTicks) return;
        _bursts.Add(new SeedBurst(w.X, w.Y, Tick, w.Id));
        Lose(w, LossKind.WentToSeed);
    }

    private void StepPlank(Walker w)
    {
        if (!Solid(w.X, w.Y + 1))
        {
            StartFalling(w);
            return;
        }
        if (w.StateTicks % PlankEveryTicks != 0) return;

        for (int i = 0; i < 6; i++)
            Terrain.PlaceIfEmpty(w.X + w.Dir * i, w.Y, Material.Plank);

        w.PlanksLeft--;
        if (w.PlanksLeft == 3) _events.PlanksRunningLow(w);

        // Is the way up and forward clear?
        bool blocked = false;
        for (int k = 1; k <= 2 && !blocked; k++)
            for (int dy = 1; dy <= BodyHeight - 2; dy++)
                if (Solid(w.X + w.Dir * k, w.Y - dy)) { blocked = true; break; }

        if (blocked)
        {
            Turn(w);
            w.SetState(WalkerState.Walking);
            return;
        }
        if (HalterBlocks(w, w.X + w.Dir * 2)) Turn(w);
        else
        {
            w.X += w.Dir * 2;
            w.Y -= 1;
        }

        if (w.PlanksLeft <= 0) w.SetState(WalkerState.Shrugging);
    }

    private void StepBurrow(Walker w)
    {
        if (w.StateTicks % BurrowEveryTicks != 0) return;
        int row = w.Y + 1;
        bool any = false;
        for (int dx = -3; dx <= 3; dx++)
        {
            var m = Terrain.Get(w.X + dx, row);
            if (m == Material.Stone && Math.Abs(dx) <= 1)
            {
                w.SetState(WalkerState.Walking);
                return;
            }
            if (Terrain.IsSolid(w.X + dx, row)) any = true;
        }
        if (!any || row >= Terrain.Height)
        {
            StartFalling(w);
            return;
        }
        for (int dx = -3; dx <= 3; dx++) Terrain.Dig(w.X + dx, row);
        w.Y++;
        if (CheckHazard(w)) return;
        if (!Solid(w.X, w.Y + 1) && !Solid(w.X - 1, w.Y + 1) && !Solid(w.X + 1, w.Y + 1))
            StartFalling(w);
    }

    private void StepTunnel(Walker w)
    {
        if (!Solid(w.X, w.Y + 1))
        {
            int d = 0;
            while (d <= StepDownDepth && !Solid(w.X, w.Y + 1 + d)) d++;
            if (d > StepDownDepth)
            {
                StartFalling(w);
                return;
            }
            w.Y += d;
        }
        if (w.StateTicks % TunnelEveryTicks != 0) return;

        // Anything left to dig ahead?
        bool more = false;
        for (int k = 1; k <= 10 && !more; k++)
            for (int dy = 0; dy < BodyHeight; dy++)
                if (Terrain.IsSolid(w.X + w.Dir * k, w.Y - dy) && w.X + w.Dir * k >= 0 && w.X + w.Dir * k < Terrain.Width)
                {
                    more = true;
                    break;
                }
        if (!more)
        {
            w.SetState(WalkerState.Walking);
            return;
        }

        for (int k = 1; k <= 4; k++)
            for (int dy = 0; dy <= BodyHeight; dy++)
                if (Terrain.Get(w.X + w.Dir * k, w.Y - dy) == Material.Stone || w.X + w.Dir * k < 0 || w.X + w.Dir * k >= Terrain.Width)
                {
                    Turn(w);
                    w.SetState(WalkerState.Walking);
                    return;
                }

        for (int k = 1; k <= 4; k++)
        {
            int top = k == 4 ? BodyHeight - 1 : BodyHeight;
            for (int dy = 0; dy <= top; dy++) Terrain.Dig(w.X + w.Dir * k, w.Y - dy);
        }
        if (HalterBlocks(w, w.X + w.Dir))
        {
            Turn(w);
            w.SetState(WalkerState.Walking);
            return;
        }
        w.X += w.Dir;
    }

    private void StepSlope(Walker w)
    {
        if (w.StateTicks % SlopeEveryTicks != 0) return;
        if (w.StateTicks == SlopeEveryTicks && !Solid(w.X, w.Y + 1))
        {
            StartFalling(w);
            return;
        }

        for (int k = 1; k <= 4; k++)
        {
            int x = w.X + w.Dir * k;
            int top = w.Y - BodyHeight + k / 2;
            int bottom = w.Y + (k + 1) / 2;
            for (int y = top; y <= bottom; y++)
                if (Terrain.Get(x, y) == Material.Stone || x < 0 || x >= Terrain.Width)
                {
                    w.SetState(WalkerState.Walking);
                    return;
                }
        }
        // Broke out into open space? Then stop digging and walk on.
        bool bodyAhead = false;
        for (int k = 1; k <= 4 && !bodyAhead; k++)
            for (int y = w.Y - BodyHeight + 2; y <= w.Y; y++)
                if (Solid(w.X + w.Dir * k, y)) { bodyAhead = true; break; }
        if (!bodyAhead && w.StateTicks > SlopeEveryTicks)
        {
            w.SetState(WalkerState.Walking);
            return;
        }

        for (int k = 1; k <= 4; k++)
        {
            int x = w.X + w.Dir * k;
            int top = w.Y - BodyHeight + k / 2;
            int bottom = w.Y + (k + 1) / 2;
            for (int y = top; y <= bottom; y++) Terrain.Dig(x, y);
        }
        // also clear the walker's own column a touch for a smooth floor
        Terrain.Dig(w.X, w.Y);

        if (HalterBlocks(w, w.X + w.Dir * 2))
        {
            Turn(w);
            w.SetState(WalkerState.Walking);
            return;
        }
        w.X += w.Dir * 2;
        w.Y += 1;
        if (CheckHazard(w)) return;
        if (!Solid(w.X, w.Y + 1))
        {
            int d = 0;
            while (d <= StepDownDepth && !Solid(w.X, w.Y + 1 + d)) d++;
            if (d > StepDownDepth) StartFalling(w);
            else
            {
                // dug out into open space: walk on
                w.Y += d;
                w.SetState(WalkerState.Walking);
            }
        }
    }
}

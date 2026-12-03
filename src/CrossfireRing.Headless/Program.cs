using CrossfireRing.Core;
using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Game;
using CrossfireRing.Core.Input;

namespace CrossfireRing.Headless;

/// <summary>
/// Drives the real simulation with no graphics device: this is how the game is verified on a machine that cannot
/// open a window. Prints PASS/FAIL per check and exits non-zero if any check fails. Image capture lives in the
/// separate debug project, so this harness and the game stay free of rasterizers.
/// </summary>
public static class Program
{
    private const float Step = 1f / 60f;
    private static int _failures;

    public static int Main()
    {
        CheckRingGeometry();

        var level = LevelFactory.Create();
        var simulation = new GameSimulation(level);
        simulation.Populate();

        CheckRunAndJump(simulation);
        CheckSniperNest(simulation);
        CheckLongRun(simulation);

        Console.WriteLine(_failures == 0 ? "ALL CHECKS PASSED" : $"{_failures} CHECK(S) FAILED");
        return _failures == 0 ? 0 : 1;
    }

    private static void CheckRingGeometry()
    {
        bool antipode = MathF.Abs(Wrap.Antipode(100f, 3840f) - 2020f) < 0.01f;
        bool seamForward = MathF.Abs(Wrap.Delta(3800f, 40f, 3840f) - 80f) < 0.01f;
        bool seamBack = MathF.Abs(Wrap.Delta(40f, 3800f, 3840f) + 80f) < 0.01f;

        Report("ring antipode wraps half a lap", antipode);
        Report("seam delta is shortest signed distance", seamForward && seamBack);
    }

    /// <summary>Holds a real input state, so this exercises the input to physics path the game uses.</summary>
    private static void CheckRunAndJump(GameSimulation simulation)
    {
        var start = simulation.LocalPosition;

        for (int tick = 0; tick < 90; tick++)
        {
            simulation.SetLocalInput(new InputState((uint)GameAction.MoveRight, 0u));
            simulation.Tick(Step);
        }

        float travelled = Wrap.Delta(start.X, simulation.LocalPosition.X, simulation.Level.Width);
        Report("holding right runs the soldier forward", travelled > 40f);

        simulation.SetLocalInput(new InputState(0u, (uint)GameAction.Jump));
        float beforeJump = simulation.LocalPosition.Y;
        float peak = beforeJump;

        for (int tick = 0; tick < 24; tick++)
        {
            simulation.Tick(Step);
            simulation.SetLocalInput(InputState.Empty);
            peak = MathF.Min(peak, simulation.LocalPosition.Y);
        }

        Report("jump lifts the soldier off the ground", peak < beforeJump - 10f);

        for (int tick = 0; tick < 90; tick++)
        {
            simulation.SetLocalInput(InputState.Empty);
            simulation.Tick(Step);
        }

        Report("gravity returns the soldier to the street",
            MathF.Abs(simulation.LocalPosition.Y - simulation.Level.StreetY) < 1.5f);
    }

    /// <summary>Walks to the nearest street nest and presses E: the signature mechanic end to end.</summary>
    private static void CheckSniperNest(GameSimulation simulation)
    {
        bool sniping = TryEnterNest(simulation, Environment.GetEnvironmentVariable("CF_DEBUG") == "1");
        Report("pressing E sets the soldier up in a nest", sniping);
        if (!sniping) return;

        for (int tick = 0; tick < 40; tick++)
        {
            simulation.SetLocalInput(InputState.Empty);
            simulation.Tick(Step);
        }

        var aim = simulation.ScopeCamera(640, 360).ScreenToWorld(new Vec2(360f, 150f));
        simulation.SetLocalAim(aim);
        simulation.SetLocalInput(new InputState(0u, (uint)GameAction.Fire));
        simulation.Tick(Step);

        Report("firing in the scope produces a shot on the far side", simulation.Context.Markers.Count > 0);

        float scopeOffset = MathF.Abs(Wrap.Delta(Wrap.Antipode(simulation.LocalPosition.X, simulation.Level.Width),
            aim.X, simulation.Level.Width));
        Report("scope aim stays inside the far-side window", scopeOffset < 300f);
    }

    private static bool TryEnterNest(GameSimulation simulation, bool debug)
    {
        var level = simulation.Level;
        var candidates = level.Nests
            .Where(nest => nest.Layer == 1)
            .OrderBy(nest => MathF.Abs(Wrap.Delta(simulation.LocalPosition.X, nest.Stand.X, level.Width)))
            .Take(4);

        foreach (var target in candidates)
        {
            for (int tick = 0; tick < 400; tick++)
            {
                var position = simulation.LocalPosition;
                float delta = Wrap.Delta(position.X, target.Stand.X, level.Width);
                if (MathF.Abs(delta) < 10f) break;

                var action = delta > 0 ? GameAction.MoveRight : GameAction.MoveLeft;
                simulation.SetLocalInput(new InputState((uint)action, 0u));
                simulation.Tick(Step);
            }

            var here = simulation.LocalPosition;
            simulation.SetLocalInput(new InputState(0u, (uint)GameAction.EnterSniper));
            simulation.Tick(Step);

            if (debug)
            {
                var found = level.FindNest(here, Level.LayerAtY(here.Y));
                Console.WriteLine($"  [dbg] at ({here.X:0},{here.Y:0}) found={(found.HasValue ? found.Value.Name : "none")}");
            }

            if (simulation.LocalSniping) return true;
        }

        return false;
    }

    private static void CheckLongRun(GameSimulation simulation)
    {
        simulation.SetLocalInput(new InputState(0u, (uint)GameAction.EnterSniper));
        simulation.Tick(Step);

        var soldiers = new List<Entity>();
        int peakBullets = 0;
        int peakSnipers = 0;

        for (int tick = 0; tick < 3600; tick++)
        {
            simulation.SetLocalInput(InputState.Empty);
            simulation.Tick(Step);

            simulation.World.Collect<Soldier>(soldiers);
            int bullets = 0;
            int snipers = 0;

            for (int i = 0; i < soldiers.Count; i++)
            {
                var entity = soldiers[i];
                if (!simulation.World.TryGet<Transform>(entity, out var transform)) continue;
                if (!simulation.World.TryGet<Soldier>(entity, out var soldier)) continue;
                if (simulation.World.TryGet<Sniper>(entity, out _)) snipers++;

                if (float.IsNaN(transform.X) || float.IsNaN(transform.Y) ||
                    transform.Y < -60f || transform.Y > Level.SewerBottom + 60f)
                {
                    Report($"soldier stayed in bounds at tick {tick}", false);
                    return;
                }

                if (soldier.Health > 0f && transform.Y > Level.SewerBottom)
                {
                    Report($"soldier above the sewer ceiling at tick {tick}", false);
                    return;
                }
            }

            simulation.World.ForEach<Bullet>((entities, _) => bullets += entities.Length);
            peakBullets = Math.Max(peakBullets, bullets);
            peakSnipers = Math.Max(peakSnipers, snipers);
        }

        simulation.World.Collect<Soldier>(soldiers);

        Console.WriteLine($"  soldiers alive   : {AliveCount(simulation, soldiers)}/{soldiers.Count}");
        Console.WriteLine($"  peak bullets     : {peakBullets}");
        Console.WriteLine($"  peak snipers     : {peakSnipers}");
        Console.WriteLine($"  kills            : {simulation.Context.Kills}");
        Console.WriteLine($"  red / blue score : {simulation.Ctf.Score[0]} / {simulation.Ctf.Score[1]}");
        Console.WriteLine($"  entities         : {simulation.World.EntityCount}");
        Console.WriteLine($"  archetypes       : {simulation.World.ArchetypeCount}");

        if (Environment.GetEnvironmentVariable("CF_DEBUG") == "1")
        {
            simulation.World.ForEach<Transform, Bot>((entities, transforms, bots) =>
            {
                for (int i = 0; i < entities.Length; i++)
                    Console.WriteLine($"  [dbg] bot x={transforms[i].X:0} y={transforms[i].Y:0} " +
                        $"role={bots[i].Role} state={bots[i].State} goal={bots[i].GoalX:0}");
            });
        }

        Report("bots fight (bullets are fired)", peakBullets > 0);
        Report("bots use sniper nests", peakSnipers > 0);
    }

    private static int AliveCount(GameSimulation simulation, List<Entity> soldiers)
    {
        int alive = 0;
        for (int i = 0; i < soldiers.Count; i++)
            if (simulation.World.TryGet<Soldier>(soldiers[i], out var soldier) && soldier.Health > 0f) alive++;

        return alive;
    }

    private static void Report(string check, bool passed)
    {
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")}  {check}");
        if (!passed) _failures++;
    }
}

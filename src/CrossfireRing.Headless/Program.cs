using CrossfireRing.Core;
using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Game;
using CrossfireRing.Core.Game.Rendering;
using CrossfireRing.Core.Input;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Headless;

/// <summary>
/// Drives the real simulation with no graphics device. By default it runs PASS/FAIL checks; with --png it
/// rasterizes frames through the same game renderers and writes PNGs, so the art, HUD and scope can be
/// inspected on a machine that cannot open a window.
/// </summary>
public static class Program
{
    private const float Step = 1f / 60f;
    private const int ViewWidth = 640;
    private const int ViewHeight = 360;

    private static int _failures;

    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] is "--png" or "--render")
            return RenderFrames(ParseRenderOptions(args));

        if (args.Length > 0 && args[0] is "--help" or "-h")
        {
            PrintUsage();
            return 0;
        }

        RunChecks();
        return _failures == 0 ? 0 : 1;
    }

    private static void PrintUsage() => Console.WriteLine("""
        CROSSFIRE RING headless harness

          dotnet run --project src/CrossfireRing.Headless
              Run the simulation checks (exit code 1 on failure).

          dotnet run --project src/CrossfireRing.Headless -- --png artifacts
              Rasterize a world frame and a scope frame to artifacts/world.png and artifacts/scope.png.

            --png <dir>     output directory (default: artifacts)
            --scale <n>     nearest-neighbour upscale for viewing, 1-8 (default: 3)
            --ticks <n>     simulation frames before the capture (default: 90)
        """);

    private static void RunChecks()
    {
        CheckRingGeometry();

        var level = LevelFactory.Create();
        var simulation = new GameSimulation(level);
        simulation.Populate();

        CheckRunAndJump(simulation);
        CheckSniperNest(simulation);
        CheckLongRun(simulation);

        Console.WriteLine(_failures == 0 ? "ALL CHECKS PASSED" : $"{_failures} CHECK(S) FAILED");
    }

    private sealed class RenderOptions
    {
        public string Directory = "artifacts";
        public int Scale = 3;
        public int Ticks = 90;
    }

    private static RenderOptions ParseRenderOptions(string[] args)
    {
        var options = new RenderOptions();

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--png":
                case "--render":
                    if (i + 1 < args.Length) options.Directory = args[++i];
                    break;
                case "--scale":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int scale))
                        options.Scale = Math.Clamp(scale, 1, 8);
                    break;
                case "--ticks":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int ticks))
                        options.Ticks = Math.Max(0, ticks);
                    break;
            }
        }

        return options;
    }

    /// <summary>Runs the game for real, then captures the two views a player sees: the world and the scope.</summary>
    private static int RenderFrames(RenderOptions options)
    {
        var simulation = new GameSimulation(LevelFactory.Create());
        simulation.Populate();

        for (int tick = 0; tick < options.Ticks; tick++)
        {
            simulation.SetLocalInput(InputState.Empty);
            simulation.Tick(Step);
        }

        var worldRenderer = new WorldRenderer();
        var hudRenderer = new HudRenderer(worldRenderer);
        var pointer = new Vec2(ViewWidth * 0.5f, ViewHeight * 0.55f);

        var world = new ImageRenderer(ViewWidth, ViewHeight, ColorRgba.Black);
        worldRenderer.Draw(world, simulation, simulation.WorldCamera(ViewWidth, ViewHeight));
        hudRenderer.Draw(world, simulation, pointer, false);
        Save(options, "world.png", world);

        bool sniping = TryEnterNest(simulation, debug: false);
        Console.WriteLine(sniping
            ? "  local soldier is set up in a nest: scope view is live"
            : "  no nest reached: scope view rendered anyway");

        var scope = new ImageRenderer(ViewWidth, ViewHeight, ColorRgba.Black);
        hudRenderer.Draw(scope, simulation, pointer, true);
        Save(options, "scope.png", scope);

        return 0;
    }

    private static void Save(RenderOptions options, string name, ImageRenderer image)
    {
        string path = Path.Combine(options.Directory, name);
        PngWriter.Save(path, image.ViewWidth, image.ViewHeight, image.Pixels, options.Scale);
        Console.WriteLine($"wrote {path} ({image.ViewWidth * options.Scale}x{image.ViewHeight * options.Scale})");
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

        var aim = simulation.ScopeCamera(ViewWidth, ViewHeight).ScreenToWorld(new Vec2(360f, 150f));
        simulation.SetLocalAim(aim);
        simulation.SetLocalInput(new InputState(0u, (uint)GameAction.Fire));
        simulation.Tick(Step);

        Report("firing in the scope produces a shot on the far side", simulation.Context.Markers.Count > 0);

        float scopeOffset = MathF.Abs(Wrap.Delta(Wrap.Antipode(simulation.LocalPosition.X, simulation.Level.Width),
            aim.X, simulation.Level.Width));
        Report("scope aim stays inside the far-side window", scopeOffset < 300f);
    }

    /// <summary>Shared by the nest check and the PNG capture, so both exercise the same walk-in path.</summary>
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
                Console.WriteLine($"  [dbg] at ({here.X:0},{here.Y:0}) target x={target.Stand.X:0} " +
                    $"found={(found.HasValue ? found.Value.Name : "none")} nestId={target.Id} " +
                    $"sniping={simulation.LocalSniping}");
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

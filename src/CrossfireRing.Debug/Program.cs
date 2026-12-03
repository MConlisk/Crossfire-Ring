using CrossfireRing.Core;
using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Game;
using CrossfireRing.Core.Game.Rendering;
using CrossfireRing.Core.Input;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Debug;

/// <summary>
/// Developer-only tools: rasterize real frames to PNG, emit sprite and glyph sheets for art review, and measure
/// bot matches for balance. Nothing here is referenced by the game or by Core, so it never ships.
/// </summary>
public static class Program
{
    private const float Step = 1f / 60f;
    private const int ViewWidth = 640;
    private const int ViewHeight = 360;

    private static readonly (string Label, SpriteId Sprite, ColorRgba Tint)[] SheetEntries =
    {
        ("SOLDIER IDLE", SpriteId.SoldierIdle, ColorRgba.White),
        ("RUN A", SpriteId.SoldierRunA, ColorRgba.White),
        ("RUN B", SpriteId.SoldierRunB, ColorRgba.White),
        ("RUN C", SpriteId.SoldierRunC, ColorRgba.White),
        ("RUN D", SpriteId.SoldierRunD, ColorRgba.White),
        ("AIM", SpriteId.SoldierAim, ColorRgba.White),
        ("SNIPER PRONE", SpriteId.SoldierSniper, ColorRgba.White),
        ("FLAG RED", SpriteId.FlagRed, ColorRgba.White),
        ("FLAG BLUE", SpriteId.FlagBlue, ColorRgba.White),
        ("BULLET", SpriteId.Bullet, ColorRgba.White),
        ("MUZZLE FLASH", SpriteId.MuzzleFlash, ColorRgba.White),
        ("IDLE + RED TINT", SpriteId.SoldierIdle, Palette.TeamRedTint),
        ("IDLE + BLUE TINT", SpriteId.SoldierIdle, Palette.TeamBlueTint)
    };

    public static int Main(string[] args)
    {
        string mode = args.Length > 0 ? args[0] : "--help";
        var options = Parse(args);

        return mode switch
        {
            "--png" => RenderFrames(options),
            "--sheet" => RenderSheets(options),
            "--match" => RunMatch(options),
            _ => Usage()
        };
    }

    private static int Usage()
    {
        Console.WriteLine("""
            CROSSFIRE RING debug tools (not part of the shipping build)

              --png <dir>      rasterize artifacts/world.png and artifacts/scope.png
              --sheet <dir>    render sprites.png (all sprites, large) and font.png (every glyph, large)

              --scale <n>         frame upscale, 1-8 (default 3)
              --sprite-scale <n>  sprite sheet cell scale (default 8)
              --glyph-scale <n>   font sheet cell scale (default 6)
              --ticks <n>         frames before a capture (default 90); match length for --match (default 36000)
            """);
        return 0;
    }

    private sealed class Options
    {
        public string Directory = "artifacts";
        public int Scale = 3;
        public int SpriteScale = 8;
        public int GlyphScale = 6;
        public int Ticks;
    }

    private static Options Parse(string[] args)
    {
        var options = new Options();

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--png":
                case "--sheet":
                case "--match":
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                        options.Directory = args[++i];
                    break;
                case "--scale":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int scale))
                        options.Scale = Math.Clamp(scale, 1, 8);
                    break;
                case "--sprite-scale":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int spriteScale))
                        options.SpriteScale = Math.Clamp(spriteScale, 1, 24);
                    break;
                case "--glyph-scale":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int glyphScale))
                        options.GlyphScale = Math.Clamp(glyphScale, 1, 16);
                    break;
                case "--ticks":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int ticks))
                        options.Ticks = Math.Max(0, ticks);
                    break;
            }
        }

        return options;
    }

    /// <summary>Runs the game, then captures the two views a player sees: the world and the scope.</summary>
    private static int RenderFrames(Options options)
    {
        var simulation = new GameSimulation(LevelFactory.Create());
        simulation.Populate();

        int ticks = options.Ticks > 0 ? options.Ticks : 90;
        for (int tick = 0; tick < ticks; tick++)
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
        Save(options, "world.png", world, options.Scale);

        bool sniping = TryEnterNest(simulation, debug: false);
        Console.WriteLine(sniping
            ? "  local soldier is set up in a nest: scope view is live"
            : "  no nest reached: scope view rendered anyway");

        var scope = new ImageRenderer(ViewWidth, ViewHeight, ColorRgba.Black);
        hudRenderer.Draw(scope, simulation, pointer, true);
        Save(options, "scope.png", scope, options.Scale);

        return 0;
    }

    /// <summary>Art review sheets: every sprite and every glyph at a large integer scale, each with a label.</summary>
    private static int RenderSheets(Options options)
    {
        Save(options, "sprites.png", BuildSpriteSheet(options.SpriteScale), 1);
        Save(options, "font.png", BuildGlyphSheet(options.GlyphScale), 1);
        return 0;
    }

    private static ImageRenderer BuildSpriteSheet(int scale)
    {
        const int columns = 4;
        const int pad = 14;
        const int labelHeight = 12;
        const int headerHeight = 20;

        int contentWidth = 0;
        int contentHeight = 0;
        foreach (var entry in SheetEntries)
        {
            var def = SpriteArt.Get(entry.Sprite);
            contentWidth = Math.Max(contentWidth, def.Width * scale);
            contentHeight = Math.Max(contentHeight, def.Height * scale);
        }

        int cellWidth = contentWidth + pad * 2;
        int cellHeight = contentHeight + pad * 2 + labelHeight;
        int rows = (SheetEntries.Length + columns - 1) / columns;
        int width = columns * cellWidth + pad;
        int height = headerHeight + rows * cellHeight + pad;

        var sheet = new ImageRenderer(width, height, new ColorRgba(18, 20, 26));
        sheet.DrawText("CROSSFIRE RING - SPRITES", pad, 6, 1f, Palette.Muzzle);

        for (int i = 0; i < SheetEntries.Length; i++)
        {
            var (label, sprite, tint) = SheetEntries[i];
            int cellX = pad + i % columns * cellWidth;
            int cellY = headerHeight + pad + i / columns * cellHeight;

            // Feet land on the baseline, which is how the game anchors sprites.
            int baseline = cellY + pad + contentHeight;
            sheet.SetCamera(new Camera2D(Vec2.Zero, width, height, 1f, 1f,
                new Vec2(cellX + cellWidth * 0.5f, baseline)));
            sheet.DrawSprite(sprite, Vec2.Zero, scale, false, false, tint);

            sheet.DrawText(label, cellX + (cellWidth - label.Length * GlyphFont.Advance) / 2,
                baseline + 3, 1f, Palette.Dust);
        }

        return sheet;
    }

    private static ImageRenderer BuildGlyphSheet(int scale)
    {
        const int columns = 12;
        const int pad = 6;
        const int headerHeight = 20;

        var characters = GlyphFont.Characters;
        int cellWidth = GlyphFont.CellWidth * scale + pad * 2;
        int cellHeight = GlyphFont.CellHeight * scale + pad * 2 + 10;
        int rows = (characters.Length + columns - 1) / columns;
        int width = columns * cellWidth + pad;
        int height = headerHeight + rows * cellHeight + pad;

        var sheet = new ImageRenderer(width, height, new ColorRgba(18, 20, 26));
        sheet.DrawText("CROSSFIRE RING - FONT 5X7", pad, 6, 1f, Palette.Muzzle);

        for (int i = 0; i < characters.Length; i++)
        {
            char character = characters[i];
            int cellX = pad + i % columns * cellWidth;
            int cellY = headerHeight + pad + i / columns * cellHeight;

            sheet.DrawText(character.ToString(), cellX + pad, cellY + pad, scale, ColorRgba.White);

            string label = character == ' ' ? "SPACE" : character.ToString();
            sheet.DrawText(label, cellX + pad, cellY + pad + GlyphFont.CellHeight * scale + 2, 1f, Palette.Dust);
        }

        return sheet;
    }

    /// <summary>Bot-only match statistics, used to tune balance: pickups and captures per minute of play.</summary>
    private static int RunMatch(Options options)
    {
        var simulation = new GameSimulation(LevelFactory.Create());
        simulation.Populate();

        int ticks = options.Ticks > 0 ? options.Ticks : 36_000;
        var previousScore = new int[2];
        var carried = new bool[2];
        int pickups = 0;
        int captures = 0;
        int flagDeaths = 0;

        for (int tick = 0; tick < ticks; tick++)
        {
            simulation.SetLocalInput(InputState.Empty);
            simulation.Tick(Step);

            if (tick % 1800 == 0) DumpProgress(simulation, tick);

            for (int team = 0; team < 2; team++)
            {
                bool now = !simulation.Ctf.Carrier[team].IsNull;
                if (now && !carried[team]) pickups++;
                if (!now && carried[team] && simulation.Ctf.Score[team] == previousScore[team]) flagDeaths++;
                carried[team] = now;

                if (simulation.Ctf.Score[team] > previousScore[team]) captures++;
                previousScore[team] = simulation.Ctf.Score[team];
            }
        }

        var soldiers = new List<Entity>();
        simulation.World.Collect<Soldier>(soldiers);

        int aliveRed = 0;
        int aliveBlue = 0;
        for (int i = 0; i < soldiers.Count; i++)
        {
            if (!simulation.World.TryGet<Soldier>(soldiers[i], out var soldier) || soldier.Health <= 0f) continue;
            if (soldier.Team == 0) aliveRed++;
            else aliveBlue++;
        }

        float seconds = ticks * Step;
        Console.WriteLine($"  simulated        : {seconds:0}s ({ticks} ticks)");
        Console.WriteLine($"  kills            : {simulation.Context.Kills}");
        Console.WriteLine($"  flag pickups     : {pickups}");
        Console.WriteLine($"  carriers killed  : {flagDeaths}");
        Console.WriteLine($"  captures         : {captures}");
        Console.WriteLine($"  red / blue score : {simulation.Ctf.Score[0]} / {simulation.Ctf.Score[1]}");
        Console.WriteLine($"  rounds won       : {simulation.Ctf.RoundWins[0]} / {simulation.Ctf.RoundWins[1]}");
        Console.WriteLine($"  alive red / blue : {aliveRed} / {aliveBlue}");
        Console.WriteLine($"  red flag at home : {simulation.Ctf.AtHome[0]}  blue flag at home: {simulation.Ctf.AtHome[1]}");

        return captures > 0 ? 0 : 1;
    }

    /// <summary>Where each team's bots actually are, so a stalled match can be diagnosed instead of guessed at.</summary>
    private static void DumpProgress(GameSimulation simulation, int tick)
    {
        var red = new List<(float X, float Y, byte Layer, byte Role, byte State)>();
        var blue = new List<(float X, float Y, byte Layer, byte Role, byte State)>();
        bool detail = Environment.GetEnvironmentVariable("CF_DEBUG") == "1";

        simulation.World.ForEach<Transform, Soldier, Bot, Body, PlayerInput>((entities, transforms, soldiers, bots,
            bodies, inputs) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                var entry = (transforms[i].X, transforms[i].Y, bodies[i].Layer, bots[i].Role, bots[i].State);
                if (soldiers[i].Team == 0) red.Add(entry);
                else blue.Add(entry);

                if (!detail) continue;
                bool carrying = simulation.World.TryGet<Carrier>(entities[i], out _);
                bool sniping = simulation.World.TryGet<Sniper>(entities[i], out _);
                Console.WriteLine($"    {(soldiers[i].Team == 0 ? "R" : "B")} x={transforms[i].X:0} y={transforms[i].Y:0} " +
                    $"L{bodies[i].Layer} role={bots[i].Role} st={bots[i].State} goal={bots[i].GoalX:0} " +
                    $"held=0x{inputs[i].Held:x} carry={(carrying ? "y" : "n")} sniping={(sniping ? "y" : "n")}");
            }
        });

        static string Span(List<(float X, float Y, byte Layer, byte Role, byte State)> team)
        {
            if (team.Count == 0) return "none";
            float min = team.Min(e => e.X);
            float max = team.Max(e => e.X);
            int snipers = team.Count(e => e.State == 1);
            int roof = team.Count(e => e.Layer == 0);
            int street = team.Count(e => e.Layer == 1);
            int sewer = team.Count(e => e.Layer == 2);
            return $"x {min:0}..{max:0}  L{roof}/{street}/{sewer}  sniping {snipers}/{team.Count}";
        }

        Console.WriteLine($"  [t={tick * Step:0}s] red {Span(red)} | blue {Span(blue)}");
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

    private static void Save(Options options, string name, ImageRenderer image, int scale)
    {
        string path = Path.Combine(options.Directory, name);
        PngWriter.Save(path, image.ViewWidth, image.ViewHeight, image.Pixels, scale);
        Console.WriteLine($"wrote {path} ({image.ViewWidth * scale}x{image.ViewHeight * scale})");
    }
}

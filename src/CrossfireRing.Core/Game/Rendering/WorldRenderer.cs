using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Core.Game.Rendering;

/// <summary>Draws the simulation through <see cref="IRenderer"/>. Holds no backend types, so it runs anywhere.</summary>
public sealed class WorldRenderer
{
    public void Draw(IRenderer renderer, GameSimulation simulation, in Camera2D camera)
    {
        var level = simulation.Level;
        renderer.SetCamera(camera);
        DrawBands(renderer, camera);

        for (int copy = -1; copy <= 1; copy++)
        {
            float offset = copy * level.Width;
            DrawFacades(renderer, level, camera, offset);
            DrawSolids(renderer, level, camera, offset);
            DrawFlags(renderer, simulation, camera, offset);
            DrawSoldiers(renderer, simulation, camera, offset);
            DrawBullets(renderer, simulation, camera, offset);
        }

        DrawMarkers(renderer, simulation, camera, 0f);
    }

    private static void DrawBands(IRenderer renderer, in Camera2D camera)
    {
        Band(renderer, camera, Level.RoofTop, Level.RoofBottom, Palette.Sky);
        Band(renderer, camera, Level.StreetTop, Level.StreetBottom, Palette.Street);
        Band(renderer, camera, Level.SewerTop, Level.SewerBottom, Palette.Sewer);
    }

    private static void Band(IRenderer renderer, in Camera2D camera, float top, float bottom, in ColorRgba color)
    {
        var a = camera.WorldToScreen(new Vec2(camera.Center.X, top));
        var b = camera.WorldToScreen(new Vec2(camera.Center.X, bottom));
        int y0 = (int)MathF.Min(a.Y, b.Y);
        int y1 = (int)MathF.Max(a.Y, b.Y);
        renderer.FillScreen(0, y0, renderer.ViewWidth, y1 - y0, color);
    }

    private static void DrawFacades(IRenderer renderer, Level level, in Camera2D camera, float offset)
    {
        for (int i = 0; i < level.Facades.Count; i++)
        {
            var facade = level.Facades[i];
            var bounds = facade.Bounds.Offset(offset, 0f);
            if (Offscreen(renderer, camera, bounds)) continue;

            renderer.FillWorld(new Vec2(bounds.Left, bounds.Top), bounds.Width, bounds.Height, Palette.Facade);

            // Window grid, the cheapest way to make a facade read as a building at this resolution.
            for (float y = bounds.Top + 12f; y < bounds.Bottom - 10f; y += 22f)
            {
                for (int column = 0; column < facade.Windows; column++)
                {
                    float x = bounds.Left + 10f + column * (bounds.Width - 20f) / facade.Windows;
                    var lit = ((int)(x + y) % 3) == 0;
                    renderer.FillWorld(new Vec2(x, y), 8f, 10f, lit ? Palette.Window : Palette.WindowDark);
                }
            }

            renderer.FillWorld(new Vec2(bounds.Left, bounds.Top), bounds.Width, 2f, Palette.FacadeTop);
        }
    }

    private static void DrawSolids(IRenderer renderer, Level level, in Camera2D camera, float offset)
    {
        for (int i = 0; i < level.Solids.Count; i++)
        {
            var solid = level.Solids[i];
            var bounds = solid.Bounds.Offset(offset, 0f);
            if (Offscreen(renderer, camera, bounds)) continue;

            var (body, top) = Colors(solid.Kind);
            renderer.FillWorld(new Vec2(bounds.Left, bounds.Top), bounds.Width, bounds.Height, body);
            renderer.FillWorld(new Vec2(bounds.Left, bounds.Top), bounds.Width, 2f, top);
        }
    }

    private static (ColorRgba Body, ColorRgba Top) Colors(SolidKind kind) => kind switch
    {
        SolidKind.RoofSlab => (Palette.Ground, Palette.GroundTop),
        SolidKind.Plank => (Palette.Plank, Palette.PlankTop),
        SolidKind.Car => (Palette.Metal, Palette.MetalTop),
        SolidKind.AcUnit => (Palette.Metal, Palette.MetalTop),
        SolidKind.Pipe => (Palette.Metal, Palette.MetalTop),
        _ => (Palette.Ground, Palette.GroundTop)
    };

    private static void DrawFlags(IRenderer renderer, GameSimulation simulation, in Camera2D camera, float offset)
    {
        for (int team = 0; team < 2; team++)
        {
            var position = simulation.Ctf.FlagPosition[team];
            var feet = new Vec2(position.X + offset, position.Y);
            var screen = camera.WorldToScreen(feet);
            if (screen.X < -64f || screen.X > renderer.ViewWidth + 64f) continue;

            var sprite = team == 0 ? SpriteId.FlagRed : SpriteId.FlagBlue;
            renderer.DrawSprite(sprite, feet, 1f, false, camera.IsFlipY, ColorRgba.White);
        }
    }

    private void DrawSoldiers(IRenderer renderer, GameSimulation simulation, in Camera2D camera, float offset)
    {
        var world = simulation.World;
        var view = camera;

        world.ForEach<Transform, Soldier, Body, RunAnim>((entities, transforms, soldiers, bodies, anims) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                var feet = new Vec2(transforms[i].X + offset, transforms[i].Y);
                var screen = view.WorldToScreen(feet);
                if (screen.X < -64f || screen.X > renderer.ViewWidth + 64f) continue;

                var body = bodies[i];
                var soldier = soldiers[i];
                bool sniping = world.Has<Sniper>(entities[i]);
                bool dead = soldier.Health <= 0f;

                renderer.FillWorld(new Vec2(feet.X - 7f, feet.Y - 1f), 14f, 2f, Palette.Shadow);

                var sprite = PickSprite(sniping, dead, body.Grounded, anims[i]);
                var tint = soldier.Team == 0 ? Palette.TeamRedTint : Palette.TeamBlueTint;
                if (soldier.HitFlash > 0f) tint = ColorRgba.White;

                renderer.DrawSprite(sprite, feet, 1f, body.Facing < 0f, view.IsFlipY, tint);
            }
        });
    }

    private static SpriteId PickSprite(bool sniping, bool dead, bool grounded, in RunAnim anim)
    {
        if (dead) return SpriteId.SoldierSniper;
        if (sniping) return SpriteId.SoldierSniper;
        if (!grounded) return SpriteId.SoldierAim;
        if (!anim.Moving) return SpriteId.SoldierIdle;

        int frame = (int)(anim.Phase % 4f);
        return frame switch
        {
            0 => SpriteId.SoldierRunA,
            1 => SpriteId.SoldierRunB,
            2 => SpriteId.SoldierRunC,
            _ => SpriteId.SoldierRunD
        };
    }

    private static void DrawBullets(IRenderer renderer, GameSimulation simulation, in Camera2D camera, float offset)
    {
        var view = camera;
        simulation.World.ForEach<Transform, Bullet>((entities, transforms, bullets) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                var position = new Vec2(transforms[i].X + offset, transforms[i].Y - 17f);
                var screen = view.WorldToScreen(position);
                if (screen.X < -16f || screen.X > renderer.ViewWidth + 16f) continue;

                renderer.FillWorld(new Vec2(position.X - 3f, position.Y - 1f), 7f, 2f,
                    bullets[i].Team == 0 ? Palette.Red : Palette.Blue);
            }
        });
    }

    /// <summary>Scope and rifle hit feedback, drawn in whichever view is active.</summary>
    public void DrawMarkers(IRenderer renderer, GameSimulation simulation, in Camera2D camera, float offset)
    {
        var markers = simulation.Context.Markers;
        for (int i = 0; i < markers.Count; i++)
        {
            var marker = markers[i];
            var point = new Vec2(marker.Point.X + offset, marker.Point.Y);
            var screen = camera.WorldToScreen(point);
            if (screen.X < -8f || screen.X > renderer.ViewWidth + 8f) continue;
            if (screen.Y < -8f || screen.Y > renderer.ViewHeight + 8f) continue;

            var color = marker.Hit ? Palette.Red : Palette.Dust;
            renderer.FillScreen((int)screen.X - 1, (int)screen.Y - 4, 2, 9, color);
            renderer.FillScreen((int)screen.X - 4, (int)screen.Y - 1, 9, 2, color);
        }
    }

    private static bool Offscreen(IRenderer renderer, in Camera2D camera, in Aabb bounds)
    {
        var screen = camera.WorldToScreen(new Vec2(bounds.X, bounds.Y));
        float width = bounds.Width * camera.Zoom;
        return screen.X + width < -16f || screen.X > renderer.ViewWidth + 16f;
    }
}

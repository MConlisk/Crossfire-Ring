using CrossfireRing.Core.Physics;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Core.Game.Rendering;

/// <summary>Scope overlay and heads-up display, all drawn from simulation state through <see cref="IRenderer"/>.</summary>
public sealed class HudRenderer
{
    private const int ScopeRadius = 146;

    private readonly WorldRenderer _worldRenderer;

    public HudRenderer(WorldRenderer worldRenderer) => _worldRenderer = worldRenderer;

    public void Draw(IRenderer renderer, GameSimulation simulation, Vec2 pointer, bool sniping)
    {
        if (sniping) DrawScope(renderer, simulation, pointer);
        else DrawWorldHud(renderer, simulation, pointer);

        DrawMatchHud(renderer, simulation);
    }

    private void DrawScope(IRenderer renderer, GameSimulation simulation, Vec2 pointer)
    {
        var farCamera = simulation.ScopeCamera(renderer.ViewWidth, renderer.ViewHeight);
        _worldRenderer.Draw(renderer, simulation, farCamera);

        // Circular lens: horizontal bars outside the circle. Cheap, and exact at pixel resolution.
        int centerX = renderer.ViewWidth / 2;
        int centerY = renderer.ViewHeight / 2;
        for (int y = 0; y < renderer.ViewHeight; y += 2)
        {
            float dy = y + 1 - centerY;
            float half = MathF.Sqrt(MathF.Max(0f, ScopeRadius * ScopeRadius - dy * dy));
            int left = (int)(centerX - half);
            int right = (int)(centerX + half);
            if (left > 0) renderer.FillScreen(0, y, left, 2, ColorRgba.Black);
            if (right < renderer.ViewWidth) renderer.FillScreen(right, y, renderer.ViewWidth - right, 2, ColorRgba.Black);
        }

        DrawReticle(renderer, pointer, centerX, centerY);

        // Watch your back: the nest is only safe from other snipers, not from someone walking up.
        DrawLocalInset(renderer, simulation);

        // Start below the match bar so the score and title stay legible while scoped.
        renderer.DrawText("ANTIPODAL WATCH", 12, 20, 1f, Palette.Muzzle);
        renderer.DrawText("FAR SIDE - INVERTED", 12, 32, 1f, Palette.Dust);

        int targets = simulation.CountTargetsInScope(0);
        renderer.DrawText(targets > 0 ? $"{targets} TARGET(S) IN SIGHT" : "NO TARGET IN SIGHT", 12, 44, 1f,
            targets > 0 ? Palette.Red : Palette.Dust);

        // Clear of the inset and the health bar in the bottom-left corner.
        renderer.DrawText("[E] BREAK COVER", 196, renderer.ViewHeight - 20, 1f, Palette.Dust);
    }

    private static void DrawReticle(IRenderer renderer, Vec2 pointer, int centerX, int centerY)
    {
        int x = (int)Math.Clamp(pointer.X, centerX - ScopeRadius + 4, centerX + ScopeRadius - 4);
        int y = (int)Math.Clamp(pointer.Y, centerY - ScopeRadius + 4, centerY + ScopeRadius - 4);

        renderer.DrawLineScreen(centerX - ScopeRadius, y, centerX + ScopeRadius, y, Palette.Muzzle.WithAlpha(60));
        renderer.DrawLineScreen(x, centerY - ScopeRadius, x, centerY + ScopeRadius, Palette.Muzzle.WithAlpha(60));
        renderer.DrawLineScreen(x - 6, y, x + 6, y, Palette.Muzzle);
        renderer.DrawLineScreen(x, y - 6, x, y + 6, Palette.Muzzle);
        renderer.FillScreen(x - 1, y - 1, 2, 2, Palette.Muzzle);
    }

    private void DrawLocalInset(IRenderer renderer, GameSimulation simulation)
    {
        const int insetX = 8;
        const int insetWidth = 176;
        const int insetHeight = 92;
        int insetY = renderer.ViewHeight - insetHeight - 28;

        var camera = new Camera2D(new Vec2(simulation.LocalPosition.X, 180f), insetWidth, insetHeight, 0.72f, 1f,
            new Vec2(insetX + insetWidth * 0.5f, insetY + insetHeight * 0.5f));

        renderer.SetClip(insetX, insetY, insetWidth, insetHeight);
        _worldRenderer.Draw(renderer, simulation, camera);
        renderer.ClearClip();

        renderer.FillScreen(insetX - 1, insetY - 1, insetWidth + 2, 1, Palette.MetalTop);
        renderer.FillScreen(insetX - 1, insetY + insetHeight, insetWidth + 2, 1, Palette.MetalTop);
        renderer.FillScreen(insetX - 1, insetY, 1, insetHeight, Palette.MetalTop);
        renderer.FillScreen(insetX + insetWidth, insetY, 1, insetHeight, Palette.MetalTop);
        renderer.DrawText("YOUR SIX", insetX + 4, insetY + 2, 1f, Palette.MetalTop);
    }

    private void DrawWorldHud(IRenderer renderer, GameSimulation simulation, Vec2 pointer)
    {
        var nest = simulation.Level.FindNest(simulation.LocalPosition,
            Level.LayerAtY(simulation.LocalPosition.Y));

        if (nest.HasValue && !simulation.LocalSniping)
        {
            string label = $"[E] SET UP IN {nest.Value.Name}";
            int width = label.Length * 6;
            renderer.FillScreen(renderer.ViewWidth / 2 - width / 2 - 6, renderer.ViewHeight - 62, width + 12, 14,
                Palette.Black.WithAlpha(150));
            renderer.DrawText(label, renderer.ViewWidth / 2 - width / 2, renderer.ViewHeight - 59, 1f, Palette.Muzzle);
        }

        if (simulation.World.TryGet<Soldier>(simulation.LocalPlayer, out var soldier) && soldier.Health <= 0f)
            renderer.DrawText("RESPAWNING...", renderer.ViewWidth / 2 - 36, renderer.ViewHeight / 2 - 30, 1f, Palette.Red);

        renderer.FillScreen((int)pointer.X - 1, (int)pointer.Y - 1, 3, 3, Palette.Muzzle.WithAlpha(120));
    }

    private static void DrawMatchHud(IRenderer renderer, GameSimulation simulation)
    {
        var ctf = simulation.Ctf;

        renderer.FillScreen(0, 0, renderer.ViewWidth, 16, Palette.Black.WithAlpha(140));
        renderer.DrawText($"RED {ctf.Score[0]}", 10, 5, 1f, Palette.Red);
        renderer.DrawText($"BLUE {ctf.Score[1]}", renderer.ViewWidth - 52, 5, 1f, Palette.Blue);
        renderer.DrawText("CROSSFIRE RING", renderer.ViewWidth / 2 - 40, 5, 1f, Palette.MetalTop);

        int health = (int)MathF.Max(0f, simulation.LocalHealth);
        renderer.FillScreen(10, renderer.ViewHeight - 22, 72, 8, Palette.Black.WithAlpha(160));
        renderer.FillScreen(11, renderer.ViewHeight - 21, (int)(70 * health / 100f), 6,
            health > 40 ? Palette.MetalTop : Palette.Red);
        renderer.DrawText($"HP {health}", 88, renderer.ViewHeight - 22, 1f, Palette.MetalTop);

        renderer.DrawText("A/D RUN  W/S CLIMB  SPACE JUMP", 10, renderer.ViewHeight - 10, 1f, Palette.Metal);
        renderer.DrawText("LMB FIRE  E SNIPER NEST", renderer.ViewWidth - 150, renderer.ViewHeight - 10, 1f, Palette.Metal);

        if (ctf.MessageTimer > 0f)
        {
            int width = ctf.Message.Length * 6;
            renderer.FillScreen(renderer.ViewWidth / 2 - width / 2 - 6, 28, width + 12, 14, Palette.Black.WithAlpha(150));
            renderer.DrawText(ctf.Message, renderer.ViewWidth / 2 - width / 2, 31, 1f, Palette.Muzzle);
        }
    }
}

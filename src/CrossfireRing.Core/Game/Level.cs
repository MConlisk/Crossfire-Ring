using CrossfireRing.Core.Physics;

namespace CrossfireRing.Core.Game;

public enum SolidKind : byte
{
    StreetGround,
    RoofSlab,
    Plank,
    Car,
    AcUnit,
    Pipe,
    SewerFloor
}

public readonly struct Solid
{
    public readonly Aabb Bounds;
    public readonly byte Layer;
    public readonly SolidKind Kind;

    public Solid(Aabb bounds, byte layer, SolidKind kind)
    {
        Bounds = bounds;
        Layer = layer;
        Kind = kind;
    }
}

/// <summary>Background facades: drawn for depth, never collided with, so the street stays passable.</summary>
public readonly struct Facade
{
    public readonly Aabb Bounds;
    public readonly int Windows;

    public Facade(Aabb bounds, int windows)
    {
        Bounds = bounds;
        Windows = windows;
    }
}

/// <summary>A hiding spot. Standing in the cover hides you from other snipers; walking past it does not.</summary>
public readonly struct Nest
{
    public readonly int Id;
    public readonly Aabb Cover;
    public readonly Vec2 Stand;
    public readonly byte Layer;
    public readonly string Name;

    public Nest(int id, Aabb cover, Vec2 stand, byte layer, string name)
    {
        Id = id;
        Cover = cover;
        Stand = stand;
        Layer = layer;
        Name = name;
    }
}

public readonly struct Ladder
{
    public readonly float X;
    public readonly float TopY;
    public readonly float BottomY;
    public readonly float HalfWidth;

    public Ladder(float x, float topY, float bottomY, float halfWidth = 7f)
    {
        X = x;
        TopY = topY;
        BottomY = bottomY;
        HalfWidth = halfWidth;
    }
}

/// <summary>
/// The ring world: one wrap-around strip, three vertical bands, one physics layer per band.
/// Walking off a roof drops you onto the street; the sewer needs a manhole.
/// </summary>
public sealed class Level
{
    public const float RoofTop = 0f;
    public const float RoofBottom = 124f;
    public const float StreetTop = 124f;
    public const float StreetBottom = 248f;
    public const float SewerTop = 248f;
    public const float SewerBottom = 360f;

    public float Width { get; init; } = 3840f;
    public List<Solid> Solids { get; } = new();
    public List<Facade> Facades { get; } = new();
    public List<Nest> Nests { get; } = new();
    public List<Ladder> Ladders { get; } = new();

    public float StreetY => 246f;
    public float SewerY => 356f;

    public static byte LayerAtY(float y) =>
        y < RoofBottom ? (byte)CollisionLayer.Roof
        : y < StreetBottom ? (byte)CollisionLayer.Street
        : (byte)CollisionLayer.Sewer;

    public static CollisionLayer LayerOf(byte layer) => (CollisionLayer)layer;

    /// <summary>Bases sit at an antipodal pair: 220 px and 220 + half the ring.</summary>
    public float FlagHomeX(int team) => Wrap.Position(220f + team * Width * 0.5f, Width);

    public Vec2 SpawnPoint(int team) => new(Wrap.Position(FlagHomeX(team) + (team == 0 ? 40f : -40f), Width), StreetY);

    public Nest? FindNest(Vec2 feet, byte layer)
    {
        for (int i = 0; i < Nests.Count; i++)
        {
            var nest = Nests[i];
            if (nest.Layer != layer) continue;
            float dx = MathF.Abs(Wrap.Delta(feet.X, nest.Stand.X, Width));
            if (dx <= 22f && MathF.Abs(feet.Y - nest.Stand.Y) <= 12f) return nest;
        }

        return null;
    }

    public Ladder? FindLadder(Vec2 feet, bool goingUp)
    {
        for (int i = 0; i < Ladders.Count; i++)
        {
            var ladder = Ladders[i];
            float dx = MathF.Abs(Wrap.Delta(feet.X, ladder.X, Width));
            if (dx > ladder.HalfWidth) continue;

            if (goingUp && feet.Y > ladder.TopY + 1f && feet.Y <= ladder.BottomY + 6f) return ladder;
            if (!goingUp && feet.Y < ladder.BottomY - 1f && feet.Y >= ladder.TopY - 6f) return ladder;
        }

        return null;
    }

    /// <summary>Builds the collision world. Solids near the seam are duplicated so wrapping needs no special case in the sweep.</summary>
    public BoxPhysicsWorld CreatePhysics()
    {
        var physics = new BoxPhysicsWorld(Width);

        for (int i = 0; i < Solids.Count; i++)
        {
            var solid = Solids[i];
            physics.Add(solid.Bounds, LayerOf(solid.Layer));

            if (solid.Bounds.Left < 220f)
                physics.Add(solid.Bounds.Offset(Width, 0f), LayerOf(solid.Layer));
            else if (solid.Bounds.Right > Width - 220f)
                physics.Add(solid.Bounds.Offset(-Width, 0f), LayerOf(solid.Layer));
        }

        return physics;
    }
}

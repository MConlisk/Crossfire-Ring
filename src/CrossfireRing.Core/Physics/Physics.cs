namespace CrossfireRing.Core.Physics;

/// <summary>The map's three play areas are separate collision layers in one vertical cross-section.</summary>
public enum CollisionLayer
{
    Roof = 0,
    Street = 1,
    Sewer = 2
}

public readonly struct CollisionResult
{
    public readonly bool Grounded;
    public readonly bool Ceiling;
    public readonly bool Wall;

    public CollisionResult(bool grounded, bool ceiling, bool wall)
    {
        Grounded = grounded;
        Ceiling = ceiling;
        Wall = wall;
    }
}

public interface IPhysicsWorld
{
    /// <summary>Axis-separated sweep. <paramref name="feet"/> is the bottom-centre of the body.</summary>
    CollisionResult Move(ref Vec2 feet, Vec2 size, Vec2 delta, CollisionLayer layer);

    bool Overlaps(Vec2 feet, Vec2 size, CollisionLayer layer);

    bool BlocksPoint(Vec2 point, CollisionLayer layer, float probeHeight = 0f);
}

/// <summary>Static AABB collision. Solids near the seam are duplicated at build time, so the sweep needs no wrap cases.</summary>
public sealed class BoxPhysicsWorld : IPhysicsWorld
{
    private readonly List<Aabb>[] _solids = { new(), new(), new() };

    public BoxPhysicsWorld(float worldWidth) => WorldWidth = worldWidth;

    public float WorldWidth { get; }

    public void Add(Aabb box, CollisionLayer layer) => _solids[(int)layer].Add(box);

    public CollisionResult Move(ref Vec2 feet, Vec2 size, Vec2 delta, CollisionLayer layer)
    {
        var box = Aabb.FromFeet(feet, size.X, size.Y);
        bool wall = false;
        bool grounded = false;
        bool ceiling = false;

        box = SweepX(box, delta.X, layer, ref wall);
        box = SweepY(box, delta.Y, layer, ref grounded, ref ceiling);
        if (!grounded && delta.Y >= 0f) grounded = ProbeGround(box, layer);

        var bottom = box.BottomCenter;
        feet = new Vec2(Wrap.Position(bottom.X, WorldWidth), bottom.Y);
        return new CollisionResult(grounded, ceiling, wall);
    }

    public bool Overlaps(Vec2 feet, Vec2 size, CollisionLayer layer)
    {
        var box = Aabb.FromFeet(feet, size.X, size.Y);
        var solids = _solids[(int)layer];
        for (int i = 0; i < solids.Count; i++)
            if (box.Intersects(solids[i])) return true;

        return false;
    }

    public bool BlocksPoint(Vec2 point, CollisionLayer layer, float probeHeight = 0f)
    {
        var box = new Aabb(point.X - 0.5f, point.Y - MathF.Max(1f, probeHeight), 1f, MathF.Max(1f, probeHeight));
        var solids = _solids[(int)layer];
        for (int i = 0; i < solids.Count; i++)
            if (box.Intersects(solids[i])) return true;

        return false;
    }

    private Aabb SweepX(Aabb box, float dx, CollisionLayer layer, ref bool wall)
    {
        if (dx == 0f) return box;

        box = box.Offset(dx, 0f);
        var solids = _solids[(int)layer];

        // Two passes: a push-out can reveal a second overlapping box in a corner.
        for (int pass = 0; pass < 2; pass++)
        {
            bool corrected = false;
            for (int i = 0; i < solids.Count; i++)
            {
                var solid = solids[i];
                if (!box.Intersects(solid)) continue;

                box = dx > 0f
                    ? new Aabb(solid.Left - box.Width, box.Y, box.Width, box.Height)
                    : new Aabb(solid.Right, box.Y, box.Width, box.Height);
                wall = true;
                corrected = true;
            }

            if (!corrected) break;
        }

        return box;
    }

    private Aabb SweepY(Aabb box, float dy, CollisionLayer layer, ref bool grounded, ref bool ceiling)
    {
        if (dy == 0f) return box;

        box = box.Offset(0f, dy);
        var solids = _solids[(int)layer];

        for (int pass = 0; pass < 2; pass++)
        {
            bool corrected = false;
            for (int i = 0; i < solids.Count; i++)
            {
                var solid = solids[i];
                if (!box.Intersects(solid)) continue;

                if (dy > 0f)
                {
                    box = new Aabb(box.X, solid.Top - box.Height, box.Width, box.Height);
                    grounded = true;
                }
                else
                {
                    box = new Aabb(box.X, solid.Bottom, box.Width, box.Height);
                    ceiling = true;
                }

                corrected = true;
            }

            if (!corrected) break;
        }

        return box;
    }

    private bool ProbeGround(Aabb box, CollisionLayer layer)
    {
        var probe = new Aabb(box.X, box.Bottom, box.Width, 1f);
        var solids = _solids[(int)layer];
        for (int i = 0; i < solids.Count; i++)
            if (probe.Intersects(solids[i])) return true;

        return false;
    }
}

using CrossfireRing.Core.Physics;

namespace CrossfireRing.Core.Game;

/// <summary>
/// Deterministic layout of the ring: eight set-piece segments, each with rooftops, a street wreck,
/// and a sewer junction. Same seed every build, so physics and netcode stay reproducible.
/// </summary>
public static class LevelFactory
{
    private const float SegmentWidth = 480f;
    private const int Segments = 8;

    public static Level Create()
    {
        var level = new Level();

        Add(level, new Aabb(0f, 246f, level.Width, 12f), CollisionLayer.Street, SolidKind.StreetGround);
        Add(level, new Aabb(0f, 356f, level.Width, 4f), CollisionLayer.Sewer, SolidKind.SewerFloor);

        var roofTops = new List<(float Left, float Right, float Top)>();

        for (int i = 0; i < Segments; i++)
        {
            float x = i * SegmentWidth;
            float topA = 64f + (i % 3) * 12f;
            float topB = 74f + (i % 2) * 16f;

            var buildingA = new Aabb(x + 20f, topA, 180f, 246f - topA);
            var buildingB = new Aabb(x + 250f, topB, 190f, 246f - topB);

            // Only the roof slab is solid; the facade below it is depth, not a wall.
            Add(level, new Aabb(buildingA.X, buildingA.Y, buildingA.Width, 6f), CollisionLayer.Roof, SolidKind.RoofSlab);
            Add(level, new Aabb(buildingB.X, buildingB.Y, buildingB.Width, 6f), CollisionLayer.Roof, SolidKind.RoofSlab);
            level.Facades.Add(new Facade(new Aabb(buildingA.X, buildingA.Y + 6f, buildingA.Width, 246f - buildingA.Y - 6f), 4));
            level.Facades.Add(new Facade(new Aabb(buildingB.X, buildingB.Y + 6f, buildingB.Width, 246f - buildingB.Y - 6f), 5));

            roofTops.Add((buildingA.X, buildingA.Right, buildingA.Y));
            roofTops.Add((buildingB.X, buildingB.Right, buildingB.Y));

            var acUnit = new Aabb(buildingA.X + 34f, buildingA.Y - 18f, 30f, 18f);
            Add(level, acUnit, CollisionLayer.Roof, SolidKind.AcUnit);
            level.Nests.Add(new Nest(level.Nests.Count, acUnit, new Vec2(acUnit.X - 15f, buildingA.Y),
                (byte)CollisionLayer.Roof, "AC UNIT"));

            var wreck = new Aabb(x + 96f, 224f, 52f, 22f);
            Add(level, wreck, CollisionLayer.Street, SolidKind.Car);
            level.Nests.Add(new Nest(level.Nests.Count, wreck, new Vec2(wreck.Right + 12f, 246f),
                (byte)CollisionLayer.Street, "WRECK"));

            Add(level, new Aabb(x + 330f, 216f, 78f, 30f), CollisionLayer.Street, SolidKind.Car);

            Add(level, new Aabb(x + 60f, 318f, 150f, 6f), CollisionLayer.Sewer, SolidKind.Pipe);
            Add(level, new Aabb(x + 262f, 296f, 120f, 6f), CollisionLayer.Sewer, SolidKind.Pipe);

            var culvert = new Aabb(x + 400f, 336f, 34f, 20f);
            Add(level, culvert, CollisionLayer.Sewer, SolidKind.Pipe);
            level.Nests.Add(new Nest(level.Nests.Count, culvert, new Vec2(culvert.X + 50f, 356f),
                (byte)CollisionLayer.Sewer, "CULVERT"));

            level.Ladders.Add(new Ladder(x + 44f, 246f, 356f));
            level.Ladders.Add(new Ladder(buildingB.Right - 26f, buildingB.Y, 246f));
        }

        BuildPlanks(level, roofTops);
        return level;
    }

    /// <summary>Planks bridge the gaps between roof slabs, including across the seam at x = 0.</summary>
    private static void BuildPlanks(Level level, List<(float Left, float Right, float Top)> roofTops)
    {
        for (int i = 0; i < roofTops.Count; i++)
        {
            var current = roofTops[i];
            var next = roofTops[(i + 1) % roofTops.Count];
            float nextLeft = next.Left < current.Left ? next.Left + level.Width : next.Left;
            float gap = nextLeft - current.Right;

            if (gap <= 8f || gap >= 120f) continue;
            if (MathF.Abs(next.Top - current.Top) > 46f) continue;

            float y = (current.Top + next.Top) * 0.5f;
            float left = current.Right < level.Width ? current.Right : current.Right - level.Width;
            Add(level, new Aabb(left, y, gap, 4f), CollisionLayer.Roof, SolidKind.Plank);
        }
    }

    private static void Add(Level level, Aabb bounds, CollisionLayer layer, SolidKind kind) =>
        level.Solids.Add(new Solid(bounds, (byte)layer, kind));
}

public static class Tuning
{
    public const float RunSpeed = 88f;
    public const float GroundAccel = 900f;
    public const float AirAccel = 420f;
    public const float Gravity = 640f;
    public const float JumpSpeed = 208f;
    public const float ClimbSpeed = 76f;
    public const float BodyWidth = 12f;
    public const float BodyHeight = 26f;

    public const float RifleCooldown = 0.24f;
    public const float RifleDamage = 34f;
    public const float BulletSpeed = 520f;
    public const float BulletLife = 1.5f;

    public const float SniperCooldown = 2.4f;
    public const float SniperDamage = 120f;
    public const float SniperExposure = 1.3f;

    public const float RespawnTime = 3f;
    public const float CaptureScore = 5f;
}

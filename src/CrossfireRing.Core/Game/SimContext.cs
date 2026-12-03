using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Physics;

namespace CrossfireRing.Core.Game;

/// <summary>Services every system shares. Keeps systems constructible and free of static state.</summary>
public sealed class SimContext
{
    public SimContext(World world, Level level, IPhysicsWorld physics, CtfState ctf)
    {
        World = world;
        Level = level;
        Physics = physics;
        Ctf = ctf;
    }

    public World World { get; }
    public Level Level { get; }
    public IPhysicsWorld Physics { get; }
    public CtfState Ctf { get; }

    /// <summary>Refreshed once per tick so targeting and damage passes never allocate or re-query archetypes.</summary>
    public List<Entity> Soldiers { get; } = new();

    public List<Entity> ToDestroy { get; } = new();

    public List<HitMarker> Markers { get; } = new();

    public int Kills { get; set; }

    public float Time { get; set; }
    public float DeltaTime { get; set; }
    public Entity LocalPlayer { get; set; } = Entity.Null;
}

public struct HitMarker
{
    public Vec2 Point;
    public float Life;
    public bool Hit;
}

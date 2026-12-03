namespace CrossfireRing.Core.Ecs;

/// <summary>Handle to a simulation object. Versioning turns stale handles into cheap no-ops instead of aliasing new entities.</summary>
public readonly struct Entity : IEquatable<Entity>
{
    public static readonly Entity Null = new(-1, 0);

    public readonly int Id;
    public readonly int Version;

    public Entity(int id, int version)
    {
        Id = id;
        Version = version;
    }

    public bool IsNull => Id < 0;

    public bool Equals(Entity other) => Id == other.Id && Version == other.Version;
    public override bool Equals(object? obj) => obj is Entity other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(Id, Version);
    public override string ToString() => $"Entity({Id}:{Version})";
}

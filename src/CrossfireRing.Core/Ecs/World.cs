namespace CrossfireRing.Core.Ecs;

public delegate void EntityAction1<T1>(Span<Entity> entities, Span<T1> c1) where T1 : unmanaged;
public delegate void EntityAction2<T1, T2>(Span<Entity> entities, Span<T1> c1, Span<T2> c2)
    where T1 : unmanaged where T2 : unmanaged;
public delegate void EntityAction3<T1, T2, T3>(Span<Entity> entities, Span<T1> c1, Span<T2> c2, Span<T3> c3)
    where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged;
public delegate void EntityAction4<T1, T2, T3, T4>(Span<Entity> entities, Span<T1> c1, Span<T2> c2, Span<T3> c3, Span<T4> c4)
    where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged where T4 : unmanaged;

public delegate void EntityAction5<T1, T2, T3, T4, T5>(Span<Entity> entities, Span<T1> c1, Span<T2> c2, Span<T3> c3, Span<T4> c4, Span<T5> c5)
    where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged where T4 : unmanaged where T5 : unmanaged;

/// <summary>
/// Entity store built on archetypes. Structural changes (create/destroy/add/remove) are explicit and are never
/// issued from inside a query; systems that kill or spawn entities stage the work and apply it in a cleanup pass.
/// </summary>
public sealed class World
{
    private static readonly Dictionary<int, Type> ComponentTypesById = new();

    private struct Record
    {
        public Archetype? Archetype;
        public int Row;
        public int Version;
    }

    private readonly Dictionary<ulong, Archetype> _archetypesByMask = new();
    private readonly List<Archetype> _archetypeList = new();
    private readonly List<int> _freeIds = new();
    private Record[] _records = new Record[256];
    private int _recordCount;

    public int EntityCount { get; private set; }
    public int ArchetypeCount => _archetypeList.Count;

    internal static Type ComponentTypeOf(int componentId) =>
        ComponentTypesById.TryGetValue(componentId, out var type)
            ? type
            : throw new InvalidOperationException($"Component id {componentId} was never registered.");

    internal static int RegisterComponentType(Type type)
    {
        int id = ComponentRegistry.Register();
        ComponentTypesById[id] = type;
        return id;
    }

    public EntityBuilder Create() => new(this);

    public bool IsAlive(Entity entity) =>
        entity.Id >= 0 && entity.Id < _recordCount &&
        _records[entity.Id].Archetype is not null &&
        _records[entity.Id].Version == entity.Version;

    public void Destroy(Entity entity)
    {
        if (!IsAlive(entity)) return;

        ref var record = ref _records[entity.Id];
        record.Archetype!.RemoveRow(record.Row);
        record.Archetype = null;
        record.Version++;
        _freeIds.Add(entity.Id);
        EntityCount--;
    }

    public bool Has<T>(Entity entity) where T : unmanaged
    {
        if (!IsAlive(entity)) return false;
        return (_records[entity.Id].Archetype!.Mask & Component<T>.Mask) != 0;
    }

    public ref T Get<T>(Entity entity) where T : unmanaged
    {
        if (!IsAlive(entity)) throw new InvalidOperationException($"{entity} is not alive.");
        ref var record = ref _records[entity.Id];
        if ((record.Archetype!.Mask & Component<T>.Mask) == 0)
            throw new InvalidOperationException($"{entity} has no {typeof(T).Name}.");
        return ref record.Archetype.Ref<T>(record.Row);
    }

    public bool TryGet<T>(Entity entity, out T value) where T : unmanaged
    {
        value = default;
        if (!Has<T>(entity)) return false;
        value = Get<T>(entity);
        return true;
    }

    public void Set<T>(Entity entity, in T value) where T : unmanaged
    {
        if (!Has<T>(entity)) Add(entity, value);
        else Get<T>(entity) = value;
    }

    public void Add<T>(Entity entity, in T value) where T : unmanaged
    {
        if (!IsAlive(entity)) return;
        if (Has<T>(entity))
        {
            Get<T>(entity) = value;
            return;
        }

        Move(entity, _records[entity.Id].Archetype!.Mask | Component<T>.Mask);
        Get<T>(entity) = value;
    }

    public void Remove<T>(Entity entity) where T : unmanaged
    {
        if (!Has<T>(entity)) return;
        Move(entity, _records[entity.Id].Archetype!.Mask & ~Component<T>.Mask);
    }

    public void ForEach<T1>(EntityAction1<T1> action) where T1 : unmanaged
    {
        for (int i = 0; i < _archetypeList.Count; i++)
        {
            var archetype = _archetypeList[i];
            if (archetype.Count == 0 || (archetype.Mask & Component<T1>.Mask) == 0) continue;
            action(archetype.EntitySpan, archetype.Span<T1>());
        }
    }

    public void ForEach<T1, T2>(EntityAction2<T1, T2> action) where T1 : unmanaged where T2 : unmanaged
    {
        ulong required = Component<T1>.Mask | Component<T2>.Mask;
        for (int i = 0; i < _archetypeList.Count; i++)
        {
            var archetype = _archetypeList[i];
            if (archetype.Count == 0 || (archetype.Mask & required) != required) continue;
            action(archetype.EntitySpan, archetype.Span<T1>(), archetype.Span<T2>());
        }
    }

    public void ForEach<T1, T2, T3>(EntityAction3<T1, T2, T3> action)
        where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged
    {
        ulong required = Component<T1>.Mask | Component<T2>.Mask | Component<T3>.Mask;
        for (int i = 0; i < _archetypeList.Count; i++)
        {
            var archetype = _archetypeList[i];
            if (archetype.Count == 0 || (archetype.Mask & required) != required) continue;
            action(archetype.EntitySpan, archetype.Span<T1>(), archetype.Span<T2>(), archetype.Span<T3>());
        }
    }

    public void ForEach<T1, T2, T3, T4>(EntityAction4<T1, T2, T3, T4> action)
        where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged where T4 : unmanaged
    {
        ulong required = Component<T1>.Mask | Component<T2>.Mask | Component<T3>.Mask | Component<T4>.Mask;
        for (int i = 0; i < _archetypeList.Count; i++)
        {
            var archetype = _archetypeList[i];
            if (archetype.Count == 0 || (archetype.Mask & required) != required) continue;
            action(archetype.EntitySpan, archetype.Span<T1>(), archetype.Span<T2>(), archetype.Span<T3>(), archetype.Span<T4>());
        }
    }

    public void ForEach<T1, T2, T3, T4, T5>(EntityAction5<T1, T2, T3, T4, T5> action)
        where T1 : unmanaged where T2 : unmanaged where T3 : unmanaged where T4 : unmanaged where T5 : unmanaged
    {
        ulong required = Component<T1>.Mask | Component<T2>.Mask | Component<T3>.Mask | Component<T4>.Mask | Component<T5>.Mask;
        for (int i = 0; i < _archetypeList.Count; i++)
        {
            var archetype = _archetypeList[i];
            if (archetype.Count == 0 || (archetype.Mask & required) != required) continue;
            action(archetype.EntitySpan, archetype.Span<T1>(), archetype.Span<T2>(), archetype.Span<T3>(),
                archetype.Span<T4>(), archetype.Span<T5>());
        }
    }

    /// <summary>Single-entity query used by systems outside their hot loop (bots, targeting, CTF logic).</summary>
    public int Collect<T>(List<Entity> results) where T : unmanaged
    {
        results.Clear();
        for (int i = 0; i < _archetypeList.Count; i++)
        {
            var archetype = _archetypeList[i];
            if (archetype.Count == 0 || (archetype.Mask & Component<T>.Mask) == 0) continue;
            var span = archetype.EntitySpan;
            for (int e = 0; e < span.Length; e++) results.Add(span[e]);
        }
        return results.Count;
    }

    internal Entity AllocateEntity(ulong mask, List<(int TypeId, object Value)> values)
    {
        int id = _freeIds.Count > 0 ? PopFreeId() : _recordCount++;
        EnsureRecordCapacity(id);

        var archetype = GetOrCreateArchetype(mask);
        int row = archetype.Count;
        archetype.Grow(row + 1);

        ref var record = ref _records[id];
        var entity = new Entity(id, record.Version);
        record.Archetype = archetype;
        record.Row = row;

        archetype.SetEntity(row, entity);
        archetype.Count = row + 1;

        for (int i = 0; i < values.Count; i++) archetype.SetBoxed(row, values[i].TypeId, values[i].Value);

        EntityCount++;
        return entity;
    }

    internal void SetRow(Entity entity, int row)
    {
        if (entity.Id < 0 || entity.Id >= _recordCount) return;
        _records[entity.Id].Row = row;
    }

    private int PopFreeId()
    {
        int last = _freeIds.Count - 1;
        int id = _freeIds[last];
        _freeIds.RemoveAt(last);
        return id;
    }

    private void EnsureRecordCapacity(int id)
    {
        if (id < _records.Length) return;
        int capacity = Math.Max(id + 1, _records.Length * 2);
        Array.Resize(ref _records, capacity);
    }

    private void Move(Entity entity, ulong newMask)
    {
        ref var record = ref _records[entity.Id];
        var source = record.Archetype!;
        if (source.Mask == newMask) return;

        var destination = GetOrCreateArchetype(newMask);
        int destinationRow = destination.Count;
        destination.Grow(destinationRow + 1);

        var sourceIds = source.ComponentIds;
        for (int i = 0; i < sourceIds.Length; i++)
        {
            int componentId = sourceIds[i];
            if (destination.Has(componentId)) source.CopyRow(componentId, record.Row, destination, destinationRow);
        }

        destination.SetEntity(destinationRow, entity);
        destination.Count = destinationRow + 1;
        source.RemoveRow(record.Row);

        record.Archetype = destination;
        record.Row = destinationRow;
    }

    private Archetype GetOrCreateArchetype(ulong mask)
    {
        if (_archetypesByMask.TryGetValue(mask, out var existing)) return existing;

        int count = 0;
        for (int i = 0; i < ComponentRegistry.MaxTypes; i++)
            if ((mask & (1UL << i)) != 0) count++;

        var ids = new int[count];
        int index = 0;
        for (int i = 0; i < ComponentRegistry.MaxTypes; i++)
            if ((mask & (1UL << i)) != 0) ids[index++] = i;

        var archetype = new Archetype(this, mask, ids);
        _archetypesByMask[mask] = archetype;
        _archetypeList.Add(archetype);
        return archetype;
    }
}

/// <summary>Fluent spawn so callers never trade in masks or row indices.</summary>
public sealed class EntityBuilder
{
    private readonly World _world;
    private readonly List<(int TypeId, object Value)> _values = new();

    internal EntityBuilder(World world) => _world = world;

    public EntityBuilder With<T>(in T value) where T : unmanaged
    {
        _values.Add((Component<T>.Id, value));
        return this;
    }

    public Entity Build() => _world.AllocateEntity(Mask(), _values);

    private ulong Mask()
    {
        ulong mask = 0UL;
        for (int i = 0; i < _values.Count; i++) mask |= 1UL << _values[i].TypeId;
        return mask;
    }
}

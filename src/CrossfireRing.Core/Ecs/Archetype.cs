namespace CrossfireRing.Core.Ecs;

/// <summary>
/// One unique component signature. Entities with the same signature share dense column arrays here,
/// so a query walks linear memory per component instead of chasing object graphs.
/// </summary>
public sealed class Archetype
{
    private readonly ComponentColumn?[] _columns = new ComponentColumn?[ComponentRegistry.MaxTypes];

    internal Archetype(World owner, ulong mask, int[] componentIds)
    {
        Owner = owner;
        Mask = mask;
        ComponentIds = componentIds;
    }

    internal World Owner { get; }
    public ulong Mask { get; }
    public int[] ComponentIds { get; }
    public Entity[] Entities { get; internal set; } = Array.Empty<Entity>();
    public int Count { get; internal set; }

    public Span<Entity> EntitySpan => Entities.AsSpan(0, Count);

    public bool Has(int componentId) => (Mask & (1UL << componentId)) != 0;

    internal void Grow(int capacity)
    {
        if (Entities.Length < capacity)
        {
            var grown = new Entity[Math.Max(capacity, Math.Max(8, Entities.Length * 2))];
            Array.Copy(Entities, grown, Entities.Length);
            Entities = grown;
        }

        for (int i = 0; i < ComponentIds.Length; i++)
        {
            var column = _columns[ComponentIds[i]] ??= CreateColumn(ComponentIds[i]);
            column.Grow(capacity);
        }
    }

    private static ComponentColumn CreateColumn(int componentId)
    {
        var type = World.ComponentTypeOf(componentId);
        return (ComponentColumn)Activator.CreateInstance(typeof(ComponentColumn<>).MakeGenericType(type))!;
    }

    internal void SetEntity(int row, Entity entity) => Entities[row] = entity;

    internal ComponentColumn Column(int componentId) =>
        _columns[componentId] ?? throw new InvalidOperationException($"Archetype has no column {componentId}.");

    internal ref T Ref<T>(int row) where T : unmanaged
    {
        var column = (ComponentColumn<T>)Column(Component<T>.Id);
        return ref column.Ref(row);
    }

    internal Span<T> Span<T>() where T : unmanaged
    {
        var column = (ComponentColumn<T>)Column(Component<T>.Id);
        return column.Items.AsSpan(0, Count);
    }

    internal void SetBoxed(int row, int componentId, object value) => Column(componentId).SetBoxed(row, value);

    internal void CopyRow(int componentId, int sourceRow, Archetype destination, int destinationRow) =>
        Column(componentId).CopyRowTo(destination.Column(componentId), sourceRow, destinationRow);

    /// <summary>Swap-remove keeps every column dense; the moved entity's record is repaired by the world.</summary>
    internal void RemoveRow(int row)
    {
        int last = Count - 1;
        for (int i = 0; i < ComponentIds.Length; i++) Column(ComponentIds[i]).SwapRemove(row, Count);

        if (row != last)
        {
            Entities[row] = Entities[last];
            Owner.SetRow(Entities[row], row);
        }

        Count = last;
    }
}

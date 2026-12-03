using System.Runtime.CompilerServices;

namespace CrossfireRing.Core.Ecs;

/// <summary>Dense typed storage for one component type inside one archetype (structure-of-arrays across components).</summary>
internal abstract class ComponentColumn
{
    public abstract void Grow(int capacity);
    public abstract void SwapRemove(int index, int count);
    public abstract void CopyRowTo(ComponentColumn destination, int sourceIndex, int destinationIndex);
    public abstract void SetBoxed(int index, object value);
}

internal sealed class ComponentColumn<T> : ComponentColumn where T : unmanaged
{
    public T[] Items = Array.Empty<T>();

    public override void Grow(int capacity)
    {
        if (Items.Length >= capacity) return;
        Array.Resize(ref Items, Math.Max(capacity, Math.Max(4, Items.Length * 2)));
    }

    public override void SwapRemove(int index, int count)
    {
        int last = count - 1;
        if (index != last) Items[index] = Items[last];
    }

    public override void CopyRowTo(ComponentColumn destination, int sourceIndex, int destinationIndex)
    {
        var target = (ComponentColumn<T>)destination;
        target.Grow(destinationIndex + 1);
        target.Items[destinationIndex] = Items[sourceIndex];
    }

    public override void SetBoxed(int index, object value) => Items[index] = (T)value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ref T Ref(int index) => ref Items[index];
}

public static class ComponentRegistry
{
    /// <summary>Mask width. Component ids are assigned on first touch, so the same build always sees the same layout.</summary>
    public const int MaxTypes = 64;

    private static int _next;

    public static int Register()
    {
        if (_next >= MaxTypes)
            throw new InvalidOperationException($"Component limit of {MaxTypes} types exceeded.");
        return _next++;
    }
}

public static class Component<T> where T : unmanaged
{
    public static readonly int Id = World.RegisterComponentType(typeof(T));
    public static readonly ulong Mask = 1UL << Id;
}

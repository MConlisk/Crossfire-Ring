using CrossfireRing.Core.Ecs;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>Applies the destruction requests queued during the tick, keeping structural changes out of queries.</summary>
public sealed class CleanupSystem : ISystem
{
    private readonly SimContext _context;

    public CleanupSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        var world = _context.World;
        var pending = _context.ToDestroy;

        for (int i = 0; i < pending.Count; i++)
        {
            if (world.IsAlive(pending[i])) world.Destroy(pending[i]);
        }

        pending.Clear();

        var markers = _context.Markers;
        for (int i = markers.Count - 1; i >= 0; i--)
        {
            var marker = markers[i];
            marker.Life -= deltaTime;
            if (marker.Life <= 0f) markers.RemoveAt(i);
            else markers[i] = marker;
        }
    }
}

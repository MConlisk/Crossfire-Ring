using CrossfireRing.Core.Ecs;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>Advances run cycles from speed, so presentation never needs its own copy of movement state.</summary>
public sealed class AnimationSystem : ISystem
{
    public void Update(float deltaTime)
    {
        _world.ForEach<RunAnim, Velocity>((entities, anims, velocities) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                float speed = MathF.Abs(velocities[i].X);
                anims[i].Moving = speed > 8f;
                anims[i].Phase += speed * deltaTime * 0.09f;
                if (anims[i].Phase > 4f) anims[i].Phase -= 4f;
            }
        });
    }

    private readonly World _world;

    public AnimationSystem(World world) => _world = world;
}

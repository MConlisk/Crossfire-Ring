using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Input;
using CrossfireRing.Core.Physics;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>
/// Turns actions into motion and hands the sweep to the physics engine. It never reads a keyboard:
/// a bot's <see cref="PlayerInput"/> drives this exact code path.
/// </summary>
public sealed class MovementSystem : ISystem
{
    private readonly SimContext _context;

    public MovementSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        var world = _context.World;
        var level = _context.Level;
        var physics = _context.Physics;

        world.ForEach<Transform, Velocity, Body, PlayerInput>((entities, transforms, velocities, bodies, inputs) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                ref var transform = ref transforms[i];
                ref var velocity = ref velocities[i];
                ref var body = ref bodies[i];
                var input = inputs[i];

                // A soldier set up in a nest is anchored: that anchor is the cost of the sight line.
                if (world.Has<Sniper>(entities[i]))
                {
                    velocity.X = 0f;
                    velocity.Y = 0f;
                    continue;
                }

                bool left = (input.Held & (uint)GameAction.MoveLeft) != 0u;
                bool right = (input.Held & (uint)GameAction.MoveRight) != 0u;
                bool up = (input.Held & (uint)GameAction.ClimbUp) != 0u;
                bool down = (input.Held & (uint)GameAction.ClimbDown) != 0u;
                bool jump = (input.Pressed & (uint)GameAction.Jump) != 0u;

                float move = (right ? 1f : 0f) - (left ? 1f : 0f);
                if (move != 0f) body.Facing = move;

                if (move == 0f && (up || down) && TryClimb(ref transform, ref body, level, up, deltaTime))
                {
                    velocity.X = 0f;
                    velocity.Y = 0f;
                    continue;
                }

                body.Climbing = false;
                float acceleration = body.Grounded ? Tuning.GroundAccel : Tuning.AirAccel;
                velocity.X = Approach(velocity.X, move * Tuning.RunSpeed, acceleration * deltaTime);
                velocity.Y += Tuning.Gravity * deltaTime;

                if (jump && body.Grounded)
                {
                    velocity.Y = -Tuning.JumpSpeed;
                    body.Grounded = false;
                }

                var feet = new Vec2(transform.X, transform.Y);
                var size = new Vec2(body.Width, body.Height);
                var delta = new Vec2(velocity.X * deltaTime, velocity.Y * deltaTime);
                var result = physics.Move(ref feet, size, delta, Level.LayerOf(body.Layer));

                body.Grounded = result.Grounded;
                if (result.Grounded && velocity.Y > 0f) velocity.Y = 0f;
                if (result.Ceiling && velocity.Y < 0f) velocity.Y = 0f;

                transform.X = feet.X;
                transform.Y = feet.Y;
                body.Layer = Level.LayerAtY(feet.Y);
            }
        });
    }

    /// <summary>Ladders are pure geometry, so climbing is just constrained vertical motion between two heights.</summary>
    private static bool TryClimb(ref Transform transform, ref Body body, Level level, bool up, float deltaTime)
    {
        var feet = new Vec2(transform.X, transform.Y);
        var ladder = level.FindLadder(feet, up);
        if (!ladder.HasValue) return false;

        var value = ladder.Value;
        float next = up ? feet.Y - Tuning.ClimbSpeed * deltaTime : feet.Y + Tuning.ClimbSpeed * deltaTime;
        next = Math.Clamp(next, value.TopY, value.BottomY);

        transform.X = Wrap.Position(value.X, level.Width);
        transform.Y = next;
        body.Climbing = next > value.TopY && next < value.BottomY;
        body.Grounded = next >= value.BottomY;
        body.Layer = Level.LayerAtY(next);
        return true;
    }

    private static float Approach(float value, float target, float maxDelta)
    {
        float difference = target - value;
        if (MathF.Abs(difference) <= maxDelta) return target;
        return value + MathF.Sign(difference) * maxDelta;
    }
}

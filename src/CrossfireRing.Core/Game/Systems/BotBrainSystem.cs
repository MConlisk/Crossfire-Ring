using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Input;
using CrossfireRing.Core.Physics;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>
/// Bots are not special: they write the same <see cref="PlayerInput"/> a human does and run through the same
/// movement, combat and sniper systems. Their only extra state is a small objective state machine.
/// </summary>
public sealed class BotBrainSystem : ISystem
{
    private readonly SimContext _context;
    private readonly Random _random = new(20260601);

    public BotBrainSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        var world = _context.World;

        world.ForEach<Transform, Body, Soldier, Bot, PlayerInput>((entities, transforms, bodies, soldiers, bots, inputs) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                var entity = entities[i];
                ref var bot = ref bots[i];
                ref var body = ref bodies[i];
                var soldier = soldiers[i];
                var feet = new Vec2(transforms[i].X, transforms[i].Y);

                if (world.TryGet<Sniper>(entity, out var sniper))
                {
                    inputs[i] = AimAcrossRing(ref bot, ref sniper, feet, soldier);
                    world.Set(entity, sniper);
                    continue;
                }

                bot.ThinkTimer -= deltaTime;
                bot.JumpTimer = MathF.Max(0f, bot.JumpTimer - deltaTime);

                if (bot.State == 2 && bot.Role == 1)
                {
                    bot.NestHold -= deltaTime;
                    if (bot.NestHold <= 0f)
                    {
                        bot.State = 0;
                        bot.SeekNestId = -1;
                    }
                }

                if (bot.ThinkTimer <= 0f)
                {
                    bot.ThinkTimer = 0.18f + (float)_random.NextDouble() * 0.12f;
                    Think(ref bot, body, soldier, feet);
                }

                inputs[i] = Steer(ref bot, ref body, feet, soldier);
            }
        });
    }

    private void Think(ref Bot bot, in Body body, in Soldier soldier, Vec2 feet)
    {
        var level = _context.Level;
        var ctf = _context.Ctf;

        if (bot.State == 2) return;

        // Attackers never detour: the flag is the objective.
        if (bot.Role == 0)
        {
            bot.State = 2;
            bot.NestHold = 6f;
            bot.GoalX = ctf.Home[1 - soldier.Team].X;
            return;
        }

        if (bot.SeekNestId < 0 || bot.SeekNestId >= level.Nests.Count) bot.SeekNestId = ChooseNest(body.Layer, feet);

        if (bot.SeekNestId < 0)
        {
            bot.State = 2;
            bot.NestHold = 8f;
            bot.GoalX = ctf.Home[1 - soldier.Team].X;
            return;
        }

        var nest = level.Nests[bot.SeekNestId];
        bot.GoalX = nest.Stand.X;

        float distance = MathF.Abs(Wrap.Delta(feet.X, nest.Stand.X, level.Width));
        if (nest.Layer == body.Layer && distance < 18f && MathF.Abs(feet.Y - nest.Stand.Y) < 16f && !IsNestTaken(nest.Id))
        {
            bot.State = 1;
            bot.NestHold = 5f + (float)_random.NextDouble() * 5f;
            bot.PressSniper = true;
        }
    }

    private bool IsNestTaken(int nestId)
    {
        var world = _context.World;
        var soldiers = _context.Soldiers;
        for (int i = 0; i < soldiers.Count; i++)
        {
            if (world.TryGet<Sniper>(soldiers[i], out var sniper) && sniper.NestId == nestId) return true;
        }

        return false;
    }

    private PlayerInput Steer(ref Bot bot, ref Body body, Vec2 feet, in Soldier soldier)
    {
        var level = _context.Level;
        uint held = 0u;
        uint pressed = 0u;

        if (bot.PressSniper)
        {
            pressed |= (uint)GameAction.EnterSniper;
            bot.PressSniper = false;
        }

        float goalX = bot.GoalX;

        // Sewer bots climb out through the manhole; everything else is reached on foot.
        if (body.Layer == (byte)CollisionLayer.Sewer)
        {
            var ladder = NearestSewerLadder(feet);
            if (ladder.HasValue)
            {
                goalX = ladder.Value.X;
                if (MathF.Abs(Wrap.Delta(feet.X, goalX, level.Width)) < 12f) held |= (uint)GameAction.ClimbUp;
            }
        }

        var target = FindEnemy(feet, body.Layer, soldier.Team, 240f);
        if (target.HasValue && body.Layer != (byte)CollisionLayer.Sewer)
        {
            float aimDelta = Wrap.Delta(feet.X, target.Value.X, level.Width);
            body.Facing = aimDelta >= 0f ? 1f : -1f;

            if (MathF.Abs(aimDelta) < 235f && MathF.Abs(target.Value.Y - feet.Y) < 24f)
            {
                held |= (uint)GameAction.Fire;

                // Only stop to shoot at close range; at distance keep advancing or the teams stall mid-map.
                if (MathF.Abs(aimDelta) < 110f) held &= ~(uint)(GameAction.MoveLeft | GameAction.MoveRight);
            }
        }

        float dx = Wrap.Delta(feet.X, goalX, level.Width);
        if (MathF.Abs(dx) > 4f && (held & (uint)(GameAction.Fire | GameAction.ClimbUp)) == 0u)
            held |= dx > 0f ? (uint)GameAction.MoveRight : (uint)GameAction.MoveLeft;

        if (body.Grounded && MathF.Abs(dx) > 26f && bot.JumpTimer <= 0f)
        {
            var ahead = new Vec2(Wrap.Position(feet.X + MathF.Sign(dx) * 9f, level.Width), feet.Y - 10f);
            if (_context.Physics.BlocksPoint(ahead, Level.LayerOf(body.Layer), 10f))
            {
                pressed |= (uint)GameAction.Jump;
                bot.JumpTimer = 0.7f;
            }
        }

        return new PlayerInput { Held = held, Pressed = pressed };
    }

    /// <summary>Sets the aim point on the far side of the ring and squeezes when an enemy is in the window.</summary>
    private PlayerInput AimAcrossRing(ref Bot bot, ref Sniper sniper, Vec2 feet, in Soldier soldier)
    {
        var level = _context.Level;
        var world = _context.World;
        uint pressed = 0u;

        if (bot.State == 1 && bot.NestHold <= 0f)
        {
            bot.State = 2;
            bot.NestHold = 7f;
            bot.SeekNestId = -1;
            bot.GoalX = _context.Ctf.Home[1 - soldier.Team].X;
            return new PlayerInput { Pressed = (uint)GameAction.EnterSniper };
        }

        float scopeCenter = Wrap.Antipode(feet.X, level.Width);
        float bestOffset = 250f;
        var aim = new Vec2(scopeCenter, feet.Y - 14f);
        bool found = false;

        var soldiers = _context.Soldiers;
        for (int i = 0; i < soldiers.Count; i++)
        {
            var other = soldiers[i];
            if (!world.TryGet<Soldier>(other, out var enemy) || enemy.Team == soldier.Team || enemy.Health <= 0f) continue;
            if (!world.TryGet<Transform>(other, out var enemyTransform)) continue;
            if (!world.TryGet<Body>(other, out var enemyBody)) continue;

            float offset = Wrap.Delta(scopeCenter, enemyTransform.X, level.Width);
            if (MathF.Abs(offset) >= bestOffset) continue;

            bestOffset = MathF.Abs(offset);
            aim = new Vec2(enemyTransform.X + bot.AimJitter, enemyTransform.Y - enemyBody.Height * 0.45f);
            found = true;
        }

        if (!found)
        {
            float sweep = MathF.Sin(_context.Time * 0.7f + feet.X * 0.01f) * 190f;
            aim = new Vec2(Wrap.Position(scopeCenter + sweep, level.Width), feet.Y - 14f);
        }

        sniper.AimX = aim.X;
        sniper.AimY = aim.Y;
        sniper.AimValid = true;

        if (found) pressed |= (uint)GameAction.Fire;
        return new PlayerInput { Pressed = pressed };
    }

    private Vec2? FindEnemy(Vec2 feet, byte layer, byte team, float range)
    {
        var world = _context.World;
        var level = _context.Level;
        var soldiers = _context.Soldiers;
        Vec2? best = null;
        float bestDistance = range;

        for (int i = 0; i < soldiers.Count; i++)
        {
            var other = soldiers[i];
            if (!world.TryGet<Soldier>(other, out var enemy) || enemy.Team == team || enemy.Health <= 0f) continue;
            if (!world.TryGet<Transform>(other, out var transform)) continue;
            if (!world.TryGet<Body>(other, out var body)) continue;
            if (body.Layer != layer) continue;

            float distance = MathF.Abs(Wrap.Delta(feet.X, transform.X, level.Width));
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = new Vec2(transform.X, transform.Y);
        }

        return best;
    }

    private int ChooseNest(byte layer, Vec2 feet)
    {
        var level = _context.Level;
        int best = -1;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < level.Nests.Count; i++)
        {
            var nest = level.Nests[i];
            if (nest.Layer != layer) continue;
            if (IsNestTaken(nest.Id)) continue;

            float distance = MathF.Abs(Wrap.Delta(feet.X, nest.Stand.X, level.Width));
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = nest.Id;
        }

        return best;
    }

    private Ladder? NearestSewerLadder(Vec2 feet)
    {
        var level = _context.Level;
        Ladder? best = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < level.Ladders.Count; i++)
        {
            var ladder = level.Ladders[i];
            if (ladder.BottomY < 300f) continue;

            float distance = MathF.Abs(Wrap.Delta(feet.X, ladder.X, level.Width));
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = ladder;
        }

        return best;
    }
}

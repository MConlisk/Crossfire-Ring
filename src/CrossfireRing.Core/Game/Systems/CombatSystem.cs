using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Input;
using CrossfireRing.Core.Physics;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>Rifle fire, projectiles and damage. Snipers bypass this: their shots happen through the scope.</summary>
public sealed class CombatSystem : ISystem
{
    private readonly SimContext _context;
    private readonly List<Shot> _shots = new();

    public CombatSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        var world = _context.World;
        float dt = deltaTime;
        _shots.Clear();

        world.ForEach<Transform, Soldier, PlayerInput, Body>((entities, transforms, soldiers, inputs, bodies) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                soldiers[i].Cooldown = MathF.Max(0f, soldiers[i].Cooldown - dt);
                soldiers[i].HitFlash = MathF.Max(0f, soldiers[i].HitFlash - dt);

                if ((inputs[i].Held & (uint)GameAction.Fire) == 0u) continue;
                if (world.Has<Sniper>(entities[i])) continue;
                if (soldiers[i].Cooldown > 0f) continue;

                soldiers[i].Cooldown = Tuning.RifleCooldown;
                float facing = bodies[i].Facing >= 0f ? 1f : -1f;
                _shots.Add(new Shot(
                    new Vec2(transforms[i].X + facing * 7f, transforms[i].Y - 17f),
                    facing,
                    soldiers[i].Team,
                    bodies[i].Layer));
            }
        });

        for (int i = 0; i < _shots.Count; i++)
        {
            var shot = _shots[i];
            world.Create()
                .With(new Transform { X = shot.Origin.X, Y = shot.Origin.Y + 17f })
                .With(new Velocity { X = shot.Direction * Tuning.BulletSpeed, Y = 0f })
                .With(new Bullet
                {
                    Team = shot.Team,
                    Damage = Tuning.RifleDamage,
                    Direction = shot.Direction,
                    Life = Tuning.BulletLife,
                    Speed = Tuning.BulletSpeed,
                    Layer = shot.Layer
                })
                .Build();
        }

        UpdateBullets(dt);
    }

    private void UpdateBullets(float deltaTime)
    {
        var world = _context.World;
        var physics = _context.Physics;
        var level = _context.Level;

        world.ForEach<Transform, Velocity, Bullet>((entities, transforms, velocities, bullets) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                bullets[i].Life -= deltaTime;
                transforms[i].X = Wrap.Position(transforms[i].X + velocities[i].X * deltaTime, level.Width);

                if (bullets[i].Life <= 0f)
                {
                    _context.ToDestroy.Add(entities[i]);
                    continue;
                }

                var point = new Vec2(transforms[i].X, transforms[i].Y);
                var layer = Level.LayerOf(bullets[i].Layer);

                if (physics.BlocksPoint(point, layer))
                {
                    _context.ToDestroy.Add(entities[i]);
                    continue;
                }

                if (TryHitSoldier(world, point, bullets[i].Team, bullets[i].Damage, entities[i]))
                    _context.ToDestroy.Add(entities[i]);
            }
        });
    }

    private bool TryHitSoldier(World world, Vec2 point, byte team, float damage, Entity bullet)
    {
        var soldiers = _context.Soldiers;
        for (int i = 0; i < soldiers.Count; i++)
        {
            var target = soldiers[i];
            if (target.Equals(bullet)) continue;
            if (!world.TryGet<Transform>(target, out var transform)) continue;
            if (!world.TryGet<Body>(target, out var body)) continue;
            if (!world.TryGet<Soldier>(target, out var soldier)) continue;
            if (soldier.Team == team || soldier.Health <= 0f) continue;

            var box = Aabb.FromFeet(new Vec2(transform.X, transform.Y), body.Width, body.Height);
            if (!box.Contains(point)) continue;

            ApplyDamage(world, target, damage);
            _context.Markers.Add(new HitMarker { Point = point, Life = 0.25f, Hit = true });
            return true;
        }

        return false;
    }

    public static void ApplyDamage(World world, Entity target, float damage)
    {
        if (!world.TryGet<Soldier>(target, out var soldier)) return;
        soldier.Health -= damage;
        soldier.HitFlash = 0.16f;
        world.Set(target, soldier);
    }

    private readonly struct Shot
    {
        public readonly Vec2 Origin;
        public readonly float Direction;
        public readonly byte Team;
        public readonly byte Layer;

        public Shot(Vec2 origin, float direction, byte team, byte layer)
        {
            Origin = origin;
            Direction = direction;
            Team = team;
            Layer = layer;
        }
    }
}

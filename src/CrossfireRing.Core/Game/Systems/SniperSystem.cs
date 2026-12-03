using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Input;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>
/// The signature mechanic. A soldier anchored in a nest aims into the background, which is the far side of
/// the ring: <c>aim = antipode(shooter) + scope offset</c>. Cover hides you from countersnipers; firing exposes
/// you for a moment; and anyone who walks up on the nest can simply shoot you while you are looking away.
/// </summary>
public sealed class SniperSystem : ISystem
{
    private readonly SimContext _context;
    private readonly List<(Entity Entity, int NestId)> _entering = new();
    private readonly List<Entity> _leaving = new();

    public SniperSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        _entering.Clear();
        _leaving.Clear();

        CollectIntent();
        ApplyIntent();
        UpdateSnipers(deltaTime);
    }

    private void CollectIntent()
    {
        var world = _context.World;
        var level = _context.Level;

        world.ForEach<Transform, Body, Soldier, PlayerInput>((entities, transforms, bodies, soldiers, inputs) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                if (soldiers[i].Health <= 0f) continue;
                if ((inputs[i].Pressed & (uint)GameAction.EnterSniper) == 0u) continue;

                var entity = entities[i];
                if (world.Has<Sniper>(entity))
                {
                    _leaving.Add(entity);
                    continue;
                }

                if (world.Has<Carrier>(entity)) continue;

                var nest = level.FindNest(new Vec2(transforms[i].X, transforms[i].Y), bodies[i].Layer);
                if (nest.HasValue && !IsOccupied(nest.Value.Id, entity)) _entering.Add((entity, nest.Value.Id));
            }
        });
    }

    private bool IsOccupied(int nestId, Entity ignore)
    {
        var world = _context.World;
        var soldiers = _context.Soldiers;
        for (int i = 0; i < soldiers.Count; i++)
        {
            var other = soldiers[i];
            if (other.Equals(ignore)) continue;
            if (world.TryGet<Sniper>(other, out var sniper) && sniper.NestId == nestId) return true;
        }

        return false;
    }

    private void ApplyIntent()
    {
        var world = _context.World;
        var level = _context.Level;

        for (int i = 0; i < _leaving.Count; i++) world.Remove<Sniper>(_leaving[i]);

        for (int i = 0; i < _entering.Count; i++)
        {
            var (entity, nestId) = _entering[i];
            var nest = level.Nests[nestId];
            world.Set(entity, new Transform { X = nest.Stand.X, Y = nest.Stand.Y });
            world.Set(entity, new Sniper
            {
                NestId = nestId,
                AimX = Wrap.Antipode(nest.Stand.X, level.Width),
                AimY = nest.Stand.Y - 14f,
                AimValid = false,
                Cooldown = 0.35f,
                Exposure = 0f
            });
        }
    }

    private void UpdateSnipers(float deltaTime)
    {
        var world = _context.World;

        world.ForEach<Transform, Sniper, PlayerInput>((entities, transforms, snipers, inputs) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                snipers[i].Cooldown = MathF.Max(0f, snipers[i].Cooldown - deltaTime);
                snipers[i].Exposure = MathF.Max(0f, snipers[i].Exposure - deltaTime);

                if ((inputs[i].Pressed & (uint)GameAction.Fire) == 0u) continue;
                if (snipers[i].Cooldown > 0f || !snipers[i].AimValid) continue;

                snipers[i].Cooldown = Tuning.SniperCooldown;
                snipers[i].Exposure = Tuning.SniperExposure;
                Fire(entities[i], new Vec2(snipers[i].AimX, snipers[i].AimY));
            }
        });
    }

    private void Fire(Entity shooter, Vec2 aim)
    {
        var world = _context.World;
        var physics = _context.Physics;
        if (!world.TryGet<Soldier>(shooter, out var marksman)) return;

        byte shooterTeam = marksman.Team;
        byte layer = Level.LayerAtY(aim.Y);

        bool blocked = physics.BlocksPoint(aim, Level.LayerOf(layer), 4f);
        bool hit = false;

        if (!blocked)
        {
            var soldiers = _context.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
            {
                var target = soldiers[i];
                if (target.Equals(shooter)) continue;
                if (!world.TryGet<Soldier>(target, out var soldier) || soldier.Health <= 0f) continue;
                if (!world.TryGet<Transform>(target, out var transform)) continue;
                if (!world.TryGet<Body>(target, out var body)) continue;
                if (body.Layer != layer) continue;

                // A sniper sitting still in cover cannot be countersniped; the muzzle flash gives them away.
                if (world.TryGet<Sniper>(target, out var defender) && defender.Exposure <= 0f) continue;

                if (soldier.Team == shooterTeam) continue;

                var box = Aabb.FromFeet(new Vec2(transform.X, transform.Y), body.Width, body.Height);
                if (!box.Contains(aim)) continue;

                CombatSystem.ApplyDamage(world, target, Tuning.SniperDamage);
                hit = true;
                break;
            }
        }

        _context.Markers.Add(new HitMarker { Point = aim, Life = 0.7f, Hit = hit });
    }
}

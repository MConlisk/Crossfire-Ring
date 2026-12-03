using CrossfireRing.Core.Ecs;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>
/// Structural changes live here, not in the systems that detect them: damage is written in place during
/// combat, then this pass turns zero health into a tombstone, a dropped flag and a respawn timer.
/// </summary>
public sealed class DeathSystem : ISystem
{
    private readonly SimContext _context;
    private readonly List<Entity> _dying = new();
    private readonly List<Entity> _respawning = new();

    public DeathSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        var world = _context.World;
        _dying.Clear();
        _respawning.Clear();

        world.ForEach<Soldier>((entities, soldiers) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                if (soldiers[i].Health > 0f) continue;
                if (world.Has<Dead>(entities[i])) continue;
                _dying.Add(entities[i]);
            }
        });

        for (int i = 0; i < _dying.Count; i++) Kill(_dying[i]);

        world.ForEach<Dead>((entities, dead) =>
        {
            for (int i = 0; i < entities.Length; i++)
            {
                dead[i].Timer -= deltaTime;
                if (dead[i].Timer <= 0f) _respawning.Add(entities[i]);
            }
        });

        for (int i = 0; i < _respawning.Count; i++) Respawn(_respawning[i]);
    }

    private void Kill(Entity entity)
    {
        var world = _context.World;
        var ctf = _context.Ctf;

        if (world.TryGet<Carrier>(entity, out var carrier))
        {
            ctf.FlagPosition[carrier.FlagTeam] = world.TryGet<Transform>(entity, out var transform)
                ? new Vec2(transform.X, transform.Y - 2f)
                : ctf.Home[carrier.FlagTeam];
            ctf.Carrier[carrier.FlagTeam] = Entity.Null;
            ctf.AtHome[carrier.FlagTeam] = false;
            world.Remove<Carrier>(entity);
            ctf.Announce($"{TeamName(carrier.FlagTeam)} FLAG DROPPED", 2f);
        }

        _context.Kills++;
        world.Remove<Sniper>(entity);
        world.Set(entity, new Velocity());
        world.Add(entity, new Dead { Timer = Tuning.RespawnTime });
    }

    private void Respawn(Entity entity)
    {
        var world = _context.World;
        if (!world.TryGet<Soldier>(entity, out var soldier)) return;

        world.Remove<Dead>(entity);
        world.Remove<Sniper>(entity);
        world.Remove<Carrier>(entity);

        soldier.Health = soldier.MaxHealth;
        soldier.Cooldown = 0f;
        soldier.HitFlash = 0f;
        world.Set(entity, soldier);

        var spawn = _context.Level.SpawnPoint(soldier.Team);
        world.Set(entity, new Transform { X = spawn.X, Y = spawn.Y });
        world.Set(entity, new Velocity());
        world.Set(entity, new Body
        {
            Width = Tuning.BodyWidth,
            Height = Tuning.BodyHeight,
            Grounded = false,
            Climbing = false,
            Facing = soldier.Team == 0 ? 1f : -1f,
            Layer = Level.LayerAtY(spawn.Y)
        });

        if (world.TryGet<Bot>(entity, out var bot))
        {
            bot.State = 0;
            bot.SeekNestId = -1;
            bot.NestHold = 0f;
            bot.GoalX = spawn.X;
            world.Set(entity, bot);
        }
    }

    private static string TeamName(byte team) => team == 0 ? "RED" : "BLUE";
}

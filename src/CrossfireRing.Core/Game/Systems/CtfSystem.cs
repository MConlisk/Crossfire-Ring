using CrossfireRing.Core.Ecs;

namespace CrossfireRing.Core.Game.Systems;

/// <summary>Flag pickup, return, capture and round scoring, all distance checks on the wrapping strip.</summary>
public sealed class CtfSystem : ISystem
{
    private readonly SimContext _context;

    public CtfSystem(SimContext context) => _context = context;

    public void Update(float deltaTime)
    {
        var ctf = _context.Ctf;
        var world = _context.World;
        var level = _context.Level;

        ctf.MessageTimer -= deltaTime;
        if (ctf.ResetTimer > 0f)
        {
            ctf.ResetTimer -= deltaTime;
            if (ctf.ResetTimer <= 0f)
            {
                ctf.Score[0] = 0;
                ctf.Score[1] = 0;
                ctf.Announce("NEW ROUND", 2f);
            }
        }

        var soldiers = _context.Soldiers;
        for (int i = 0; i < soldiers.Count; i++)
        {
            var entity = soldiers[i];
            if (!world.TryGet<Transform>(entity, out var transform)) continue;
            if (!world.TryGet<Soldier>(entity, out var soldier) || soldier.Health <= 0f) continue;

            var feet = new Vec2(transform.X, transform.Y);

            if (world.TryGet<Carrier>(entity, out var carrier))
            {
                ctf.FlagPosition[carrier.FlagTeam] = feet;
                ctf.Carrier[carrier.FlagTeam] = entity;

                float homeDistance = MathF.Abs(Wrap.Delta(ctf.Home[soldier.Team].X, feet.X, level.Width));
                if (homeDistance < 20f && MathF.Abs(feet.Y - ctf.Home[soldier.Team].Y) < 34f)
                    Capture(entity, soldier.Team);
                continue;
            }

            for (int flagTeam = 0; flagTeam < 2; flagTeam++)
            {
                if (!ctf.Carrier[flagTeam].IsNull) continue;

                float distance = MathF.Abs(Wrap.Delta(ctf.FlagPosition[flagTeam].X, feet.X, level.Width));
                if (distance > 14f) continue;
                if (MathF.Abs(ctf.FlagPosition[flagTeam].Y - feet.Y) > 28f) continue;

                if (flagTeam == soldier.Team)
                {
                    // Touching your own dropped flag sends it home instead of picking it up.
                    if (ctf.AtHome[flagTeam]) continue;
                    ctf.FlagPosition[flagTeam] = ctf.Home[flagTeam];
                    ctf.AtHome[flagTeam] = true;
                    ctf.Announce($"{TeamName((byte)flagTeam)} FLAG RETURNED", 2f);
                    continue;
                }

                world.Add(entity, new Carrier { FlagTeam = (byte)flagTeam });
                ctf.Carrier[flagTeam] = entity;
                ctf.FlagPosition[flagTeam] = feet;
                ctf.AtHome[flagTeam] = false;
                ctf.Announce($"{TeamName(soldier.Team)} HAS THE FLAG", 2.5f);
                break;
            }
        }
    }

    private void Capture(Entity entity, byte team)
    {
        var world = _context.World;
        var ctf = _context.Ctf;

        world.Remove<Carrier>(entity);
        ctf.Score[team]++;
        ctf.ResetFlags();
        RespawnAll();

        if (ctf.Score[team] >= Tuning.CaptureScore)
        {
            ctf.RoundWins[team]++;
            ctf.Announce($"{TeamName(team)} WINS THE ROUND", 4f);
            ctf.ResetTimer = 4f;
        }
        else
        {
            ctf.Announce($"{TeamName(team)} SCORES", 3f);
        }
    }

    /// <summary>Everyone back to base after a capture, which also clears any nest camping.</summary>
    private void RespawnAll()
    {
        var world = _context.World;
        var level = _context.Level;
        var soldiers = _context.Soldiers;

        for (int i = 0; i < soldiers.Count; i++)
        {
            var entity = soldiers[i];
            if (!world.TryGet<Soldier>(entity, out var soldier)) continue;

            world.Remove<Carrier>(entity);
            world.Remove<Sniper>(entity);
            world.Remove<Dead>(entity);

            soldier.Health = soldier.MaxHealth;
            soldier.Cooldown = 0f;
            world.Set(entity, soldier);

            var spawn = level.SpawnPoint(soldier.Team);
            world.Set(entity, new Transform { X = spawn.X, Y = spawn.Y });
            world.Set(entity, new Velocity());
            world.Set(entity, new Body
            {
                Width = Tuning.BodyWidth,
                Height = Tuning.BodyHeight,
                Facing = soldier.Team == 0 ? 1f : -1f,
                Layer = Level.LayerAtY(spawn.Y)
            });
        }
    }

    private static string TeamName(byte team) => team == 0 ? "RED" : "BLUE";
}

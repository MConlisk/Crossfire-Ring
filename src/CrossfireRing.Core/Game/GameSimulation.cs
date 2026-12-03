using CrossfireRing.Core.Ecs;
using CrossfireRing.Core.Game.Systems;
using CrossfireRing.Core.Input;
using CrossfireRing.Core.Physics;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Core.Game;

/// <summary>
/// Composition root of the simulation: owns the world, the level, the schedule and the local player handle.
/// Everything here is backend agnostic, which is what lets the headless harness run the same game.
/// </summary>
public sealed class GameSimulation
{
    private readonly Random _random = new(7);
    private readonly List<Entity> _soldierBuffer = new();

    public GameSimulation(Level level)
    {
        Level = level;
        Physics = level.CreatePhysics();
        Context = new SimContext(World, level, Physics, Ctf);

        Ctf.Home[0] = new Vec2(level.FlagHomeX(0), level.StreetY);
        Ctf.Home[1] = new Vec2(level.FlagHomeX(1), level.StreetY);
        Ctf.ResetFlags();

        Schedule.Add(new BotBrainSystem(Context));
        Schedule.Add(new MovementSystem(Context));
        Schedule.Add(new AnimationSystem(World));
        Schedule.Add(new CombatSystem(Context));
        Schedule.Add(new SniperSystem(Context));
        Schedule.Add(new CtfSystem(Context));
        Schedule.Add(new DeathSystem(Context));
        Schedule.Add(new CleanupSystem(Context));
    }

    public World World { get; } = new();
    public Level Level { get; }
    public CtfState Ctf { get; } = new();
    public IPhysicsWorld Physics { get; }
    public SimContext Context { get; }
    public SystemSchedule Schedule { get; } = new();

    public Entity LocalPlayer { get; private set; } = Entity.Null;
    public bool LocalSniping => World.TryGet<Sniper>(LocalPlayer, out _);

    public Vec2 LocalPosition =>
        World.TryGet<Transform>(LocalPlayer, out var transform) ? new Vec2(transform.X, transform.Y) : Vec2.Zero;

    public float LocalHealth => World.TryGet<Soldier>(LocalPlayer, out var soldier) ? soldier.Health : 0f;

    /// <summary>Spawns the local soldier plus a bot squad per team, seeded across all three levels.</summary>
    public void Populate(int soldiersPerTeam = 4)
    {
        LocalPlayer = SpawnSoldier(0, Level.SpawnPoint(0), false, 1f);

        for (int i = 0; i < soldiersPerTeam - 1; i++)
            SpawnBot(0, Level.SpawnPoint(0), 1f);

        for (int i = 0; i < soldiersPerTeam; i++)
            SpawnBot(1, Level.SpawnPoint(1), -1f);

        SpawnBotAtLayer(0, (byte)CollisionLayer.Roof);
        SpawnBotAtLayer(1, (byte)CollisionLayer.Roof);
        SpawnBotAtLayer(0, (byte)CollisionLayer.Sewer);
        SpawnBotAtLayer(1, (byte)CollisionLayer.Sewer);
    }

    public Entity SpawnSoldier(byte team, Vec2 position, bool isBot, float facing)
    {
        var feet = new Vec2(Wrap.Position(position.X, Level.Width), position.Y);
        var builder = World.Create()
            .With(new Transform { X = feet.X, Y = feet.Y })
            .With(new Velocity())
            .With(new Body
            {
                Width = Tuning.BodyWidth,
                Height = Tuning.BodyHeight,
                Facing = facing,
                Layer = Level.LayerAtY(feet.Y)
            })
            .With(new Soldier { Team = team, Health = 100f, MaxHealth = 100f })
            .With(new PlayerInput())
            .With(new RunAnim());

        if (isBot)
        {
            builder = builder.With(new Bot
            {
                State = 0,
                Role = _random.NextDouble() < 0.3 ? (byte)1 : (byte)0,
                SeekNestId = -1,
                ThinkTimer = (float)_random.NextDouble() * 0.2f,
                Seed = (uint)_random.Next(),
                AimJitter = (float)(_random.NextDouble() * 14.0 - 7.0)
            });
        }

        return builder.Build();
    }

    private void SpawnBot(byte team, Vec2 position, float facing) => SpawnSoldier(team, position, true, facing);

    private void SpawnBotAtLayer(byte team, byte layer)
    {
        for (int i = 0; i < Level.Nests.Count; i++)
        {
            var nest = Level.Nests[i];
            if (nest.Layer != layer) continue;
            if (nestsTakenForSpawn.Contains(nest.Id)) continue;

            nestsTakenForSpawn.Add(nest.Id);
            SpawnBot(team, new Vec2(nest.Stand.X + 28f, nest.Stand.Y), team == 0 ? 1f : -1f);
            return;
        }
    }

    private readonly HashSet<int> nestsTakenForSpawn = new();

    public void SetLocalInput(InputState input)
    {
        if (LocalPlayer.IsNull) return;
        World.Set(LocalPlayer, new PlayerInput { Held = input.Held, Pressed = input.Pressed });
    }

    /// <summary>The host converts the mouse into ring coordinates through the scope camera and hands them over.</summary>
    public void SetLocalAim(Vec2 farPoint)
    {
        if (!World.TryGet<Sniper>(LocalPlayer, out var sniper)) return;
        sniper.AimX = farPoint.X;
        sniper.AimY = farPoint.Y;
        sniper.AimValid = true;
        World.Set(LocalPlayer, sniper);
    }

    public Camera2D ScopeCamera(int viewWidth, int viewHeight) =>
        new(new Vec2(Wrap.Antipode(LocalPosition.X, Level.Width), 180f), viewWidth, viewHeight, 1.15f, -1f);

    public Camera2D WorldCamera(int viewWidth, int viewHeight) =>
        new(new Vec2(LocalPosition.X, 180f), viewWidth, viewHeight);

    public int CountTargetsInScope(byte team)
    {
        var world = World;
        World.Collect<Soldier>(_soldierBuffer);
        int count = 0;

        for (int i = 0; i < _soldierBuffer.Count; i++)
        {
            var entity = _soldierBuffer[i];
            if (!world.TryGet<Soldier>(entity, out var soldier) || soldier.Team == team || soldier.Health <= 0f) continue;
            if (!world.TryGet<Transform>(entity, out var transform)) continue;

            float offset = Wrap.Delta(Wrap.Antipode(LocalPosition.X, Level.Width), transform.X, Level.Width);
            if (MathF.Abs(offset) < 250f) count++;
        }

        return count;
    }

    public void Tick(float deltaTime)
    {
        Context.DeltaTime = deltaTime;
        Context.Time += deltaTime;
        Context.LocalPlayer = LocalPlayer;

        World.Collect<Soldier>(Context.Soldiers);
        Schedule.Update(deltaTime);

        // Edge-triggered actions are consumed once per tick, whichever source produced them.
        World.ForEach<PlayerInput>((entities, inputs) =>
        {
            for (int i = 0; i < entities.Length; i++) inputs[i].Pressed = 0u;
        });
    }
}

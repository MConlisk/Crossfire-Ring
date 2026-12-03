namespace CrossfireRing.Core.Game;

/// <summary>Feet anchor, matching <see cref="Aabb.FromFeet"/> and the sprite draw origin.</summary>
public struct Transform
{
    public float X;
    public float Y;
}

public struct Velocity
{
    public float X;
    public float Y;
}

public struct Body
{
    public float Width;
    public float Height;
    public bool Grounded;
    public bool Climbing;
    public float Facing;
    public byte Layer;
}

public struct Soldier
{
    public byte Team;
    public float Health;
    public float MaxHealth;
    public float Cooldown;
    public float HitFlash;
}

/// <summary>Same contract the human input produces, stored per entity so bots and players share every system.</summary>
public struct PlayerInput
{
    public uint Held;
    public uint Pressed;
}

/// <summary>Present only while a soldier is set up in a nest: that archetype is exactly what a sniper query wants.</summary>
public struct Sniper
{
    public int NestId;
    public float AimX;
    public float AimY;
    public bool AimValid;
    public float Cooldown;
    public float Exposure;
}

public struct Carrier
{
    public byte FlagTeam;
}

public struct Dead
{
    public float Timer;
}

public struct Bot
{
    public float ThinkTimer;
    public float JumpTimer;
    public float GoalX;
    public float NestHold;

    /// <summary>Burst cadence: bots squeeze for a moment, then let off, instead of holding the trigger.</summary>
    public float FireTimer;
    public bool Firing;
    public int SeekNestId;
    public byte State;
    public byte Role;
    public bool PressSniper;
    public uint Seed;
    public float AimJitter;
}

public struct Bullet
{
    public byte Team;
    public float Damage;
    public float Direction;
    public float Life;
    public float Speed;
    public byte Layer;
}

public struct RunAnim
{
    public float Phase;
    public bool Moving;
}

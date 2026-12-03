using CrossfireRing.Core.Ecs;

namespace CrossfireRing.Core.Game;

/// <summary>Flag and score state for the two antipodal bases. Kept out of the ECS: it is match state, not per-entity data.</summary>
public sealed class CtfState
{
    public readonly Vec2[] Home = new Vec2[2];
    public readonly Vec2[] FlagPosition = new Vec2[2];
    public readonly bool[] AtHome = { true, true };
    public readonly Entity[] Carrier = { Entity.Null, Entity.Null };
    public readonly int[] Score = new int[2];

    /// <summary>Rounds won, kept across the score reset so a finished match still shows what happened.</summary>
    public readonly int[] RoundWins = new int[2];

    public string Message = "CAPTURE THE FLAG";
    public float MessageTimer = 3f;
    public float ResetTimer;

    public void ResetFlags()
    {
        for (int team = 0; team < 2; team++)
        {
            FlagPosition[team] = Home[team];
            AtHome[team] = true;
            Carrier[team] = Entity.Null;
        }
    }

    public void Announce(string message, float duration = 3f)
    {
        Message = message;
        MessageTimer = duration;
    }
}

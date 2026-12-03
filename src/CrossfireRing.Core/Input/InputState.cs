namespace CrossfireRing.Core.Input;

/// <summary>Semantic actions only: no key codes leak past the input engine, so AI and network peers drive the same systems.</summary>
[Flags]
public enum GameAction : uint
{
    None = 0,
    MoveLeft = 1u << 0,
    MoveRight = 1u << 1,
    ClimbUp = 1u << 2,
    ClimbDown = 1u << 3,
    Jump = 1u << 4,
    Fire = 1u << 5,
    EnterSniper = 1u << 6,
    DropFlag = 1u << 7
}

/// <summary>One frame of held and edge-triggered actions, packed into two bit fields.</summary>
public readonly struct InputState
{
    public static readonly InputState Empty = new(0u, 0u);

    public readonly uint Held;
    public readonly uint Pressed;

    public InputState(uint held, uint pressed)
    {
        Held = held;
        Pressed = pressed;
    }

    public bool IsHeld(GameAction action) => (Held & (uint)action) != 0u;
    public bool IsPressed(GameAction action) => (Pressed & (uint)action) != 0u;
}

/// <summary>
/// Device abstraction. Keyboard, gamepad, replay file or bot all produce an <see cref="InputState"/>;
/// nothing downstream knows which one it was.
/// </summary>
public interface IInputSource
{
    InputState Poll(float deltaTime);
}

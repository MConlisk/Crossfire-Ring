namespace CrossfireRing.Core;

public readonly struct Vec2 : IEquatable<Vec2>
{
    public static readonly Vec2 Zero = new(0f, 0f);

    public readonly float X;
    public readonly float Y;

    public Vec2(float x, float y)
    {
        X = x;
        Y = y;
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, float scalar) => new(a.X * scalar, a.Y * scalar);
    public static Vec2 operator *(float scalar, Vec2 a) => a * scalar;
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);

    public float LengthSquared => X * X + Y * Y;
    public float Length => MathF.Sqrt(LengthSquared);

    public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    public bool Equals(Vec2 other) => X.Equals(other.X) && Y.Equals(other.Y);
    public override bool Equals(object? obj) => obj is Vec2 other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X:0.##}, {Y:0.##})";
}

public readonly struct Aabb
{
    public readonly float X;
    public readonly float Y;
    public readonly float Width;
    public readonly float Height;

    public Aabb(float x, float y, float width, float height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public float Left => X;
    public float Right => X + Width;
    public float Top => Y;
    public float Bottom => Y + Height;
    public Vec2 Center => new(X + Width * 0.5f, Y + Height * 0.5f);
    public Vec2 BottomCenter => new(X + Width * 0.5f, Y + Height);

    public bool Intersects(in Aabb other) =>
        Left < other.Right && Right > other.Left && Top < other.Bottom && Bottom > other.Top;

    public bool Contains(in Vec2 point) =>
        point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;

    public Aabb Offset(float dx, float dy) => new(X + dx, Y + dy, Width, Height);

    public Aabb Inflate(float amount) => new(X - amount, Y - amount, Width + amount * 2f, Height + amount * 2f);

    /// <summary>Body boxes are anchored at the feet so movement physics and sprite drawing share one origin.</summary>
    public static Aabb FromFeet(in Vec2 feet, float width, float height) =>
        new(feet.X - width * 0.5f, feet.Y - height, width, height);

    public override string ToString() => $"[{X:0.#},{Y:0.#} {Width:0.#}x{Height:0.#}]";
}

/// <summary>Arithmetic for the ring-shaped world: every horizontal position wraps at the map seam.</summary>
public static class Wrap
{
    public static float Position(float x, float width)
    {
        float wrapped = x % width;
        return wrapped < 0f ? wrapped + width : wrapped;
    }

    /// <summary>Shortest signed distance from <paramref name="to"/> to <paramref name="from"/> across the seam.</summary>
    public static float Delta(float from, float to, float width)
    {
        float delta = (to - from) % width;
        if (delta > width * 0.5f) delta -= width;
        else if (delta < -width * 0.5f) delta += width;
        return delta;
    }

    public static float Antipode(float x, float width) => Position(x + width * 0.5f, width);
}

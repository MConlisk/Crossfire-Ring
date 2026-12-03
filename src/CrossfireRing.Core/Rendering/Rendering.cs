namespace CrossfireRing.Core.Rendering;

public readonly struct ColorRgba
{
    public readonly byte R;
    public readonly byte G;
    public readonly byte B;
    public readonly byte A;

    public ColorRgba(byte r, byte g, byte b, byte a = 255)
    {
        R = r;
        G = g;
        B = b;
        A = a;
    }

    public static readonly ColorRgba Transparent = new(0, 0, 0, 0);
    public static readonly ColorRgba Black = new(0, 0, 0);
    public static readonly ColorRgba White = new(255, 255, 255);
    public static readonly ColorRgba Red = new(206, 64, 64);
    public static readonly ColorRgba Blue = new(66, 108, 206);
    public static readonly ColorRgba Amber = new(232, 180, 76);

    public static ColorRgba FromHex(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public ColorRgba WithAlpha(byte alpha) => new(R, G, B, alpha);
}

public enum SpriteId
{
    SoldierIdle,
    SoldierRunA,
    SoldierRunB,
    SoldierRunC,
    SoldierRunD,
    SoldierAim,
    SoldierSniper,
    FlagRed,
    FlagBlue,
    Bullet,
    MuzzleFlash
}

/// <summary>
/// Virtual-pixel camera in a straight coordinate space. Ring wrapping is the draw loop's job: it renders three
/// translated copies and lets the surface clip. <see cref="FlipY"/> inverts the antipodal scope view, which shows
/// the far side of the ring upside down because you are looking across the void at it.
/// </summary>
public readonly struct Camera2D
{
    public readonly Vec2 Center;
    public readonly int ViewWidth;
    public readonly int ViewHeight;
    public readonly float Zoom;
    public readonly float FlipY;

    /// <summary>
    /// Where the camera centre lands in frame coordinates. Full-frame cameras put it in the middle; an inset
    /// camera puts it at the inset's centre so its output draws into that rectangle instead of the top-left corner.
    /// </summary>
    public readonly Vec2 Origin;

    public Camera2D(Vec2 center, int viewWidth, int viewHeight, float zoom = 1f, float flipY = 1f, Vec2? origin = null)
    {
        Center = center;
        ViewWidth = viewWidth;
        ViewHeight = viewHeight;
        Zoom = zoom;
        FlipY = flipY;
        Origin = origin ?? new Vec2(viewWidth * 0.5f, viewHeight * 0.5f);
    }

    public bool IsFlipY => FlipY < 0f;

    public Vec2 WorldToScreen(in Vec2 world)
    {
        float dx = world.X - Center.X;
        float dy = world.Y - Center.Y;
        return new Vec2(Origin.X + dx * Zoom, Origin.Y + dy * Zoom * FlipY);
    }

    public Vec2 ScreenToWorld(in Vec2 screen)
    {
        float dx = (screen.X - Origin.X) / Zoom;
        float dy = (screen.Y - Origin.Y) / (Zoom * FlipY);
        return new Vec2(Center.X + dx, Center.Y + dy);
    }
}

/// <summary>
/// Backend abstraction. Core never references MonoGame: it draws through this interface, which the desktop
/// host implements against a 640x360 virtual surface.
/// </summary>
public interface IRenderer
{
    int ViewWidth { get; }
    int ViewHeight { get; }

    void SetCamera(in Camera2D camera);
    void SetClip(int x, int y, int width, int height);
    void ClearClip();

    void DrawSprite(SpriteId sprite, in Vec2 feet, float scale, bool flipX, bool flipY, in ColorRgba tint);
    void FillWorld(in Vec2 topLeft, float width, float height, in ColorRgba color);
    void FillScreen(int x, int y, int width, int height, in ColorRgba color);
    void DrawLineScreen(int x0, int y0, int x1, int y1, in ColorRgba color);
    void DrawText(string text, int x, int y, float scale, in ColorRgba color);
}

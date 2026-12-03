using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Core.Game.Rendering;

public static class Palette
{
    public static readonly ColorRgba Sky = new(20, 24, 38);
    public static readonly ColorRgba Street = new(30, 32, 42);
    public static readonly ColorRgba Sewer = new(13, 15, 20);

    public static readonly ColorRgba Facade = new(40, 45, 58);
    public static readonly ColorRgba FacadeTop = new(56, 62, 78);
    public static readonly ColorRgba Window = new(176, 146, 84);
    public static readonly ColorRgba WindowDark = new(34, 38, 50);

    public static readonly ColorRgba Ground = new(52, 54, 62);
    public static readonly ColorRgba GroundTop = new(88, 92, 100);
    public static readonly ColorRgba Metal = new(70, 75, 86);
    public static readonly ColorRgba MetalTop = new(110, 116, 128);
    public static readonly ColorRgba Plank = new(104, 78, 54);
    public static readonly ColorRgba PlankTop = new(134, 104, 74);

    public static readonly ColorRgba Black = new(0, 0, 0);
    public static readonly ColorRgba Red = new(198, 66, 62);
    public static readonly ColorRgba Blue = new(66, 110, 200);
    public static readonly ColorRgba Shadow = new(0, 0, 0, 90);
    public static readonly ColorRgba Muzzle = new(255, 214, 120);
    public static readonly ColorRgba TeamRedTint = new(255, 198, 186);
    public static readonly ColorRgba TeamBlueTint = new(186, 206, 255);
    public static readonly ColorRgba Dust = new(150, 140, 120);
}

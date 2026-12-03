using CrossfireRing.Core.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CrossfireRing;

/// <summary>
/// Uploads the shared bitmaps from <see cref="SpriteArt"/> and <see cref="GlyphFont"/> to textures. The art
/// itself lives in Core, so the headless renderer draws exactly what the window draws.
/// </summary>
public sealed class PixelSprites
{
    private readonly Dictionary<SpriteId, Texture2D> _sprites = new();
    private readonly Texture2D _fallback;

    public PixelSprites(GraphicsDevice device)
    {
        foreach (var sprite in Enum.GetValues<SpriteId>())
            _sprites[sprite] = Upload(device, SpriteArt.Get(sprite));

        _fallback = _sprites[SpriteId.Bullet];
        FontAtlas = Upload(device, GlyphFont.Atlas);
    }

    public Texture2D FontAtlas { get; }

    public Texture2D Get(SpriteId sprite) => _sprites.TryGetValue(sprite, out var texture) ? texture : _fallback;

    public bool TryGetGlyph(char character, out Rectangle source)
    {
        if (GlyphFont.TryGetCell(character, out int x, out int y))
        {
            source = new Rectangle(x, y, GlyphFont.CellWidth, GlyphFont.CellHeight);
            return true;
        }

        source = Rectangle.Empty;
        return false;
    }

    private static Texture2D Upload(GraphicsDevice device, SpriteDef def)
    {
        var pixels = new Color[def.Pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            var color = def.Pixels[i];
            pixels[i] = new Color(color.R, color.G, color.B, color.A);
        }

        var texture = new Texture2D(device, def.Width, def.Height);
        texture.SetData(pixels);
        return texture;
    }
}

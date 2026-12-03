using CrossfireRing.Core;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Headless;

/// <summary>
/// CPU implementation of <see cref="IRenderer"/>: it receives the exact draw calls the MonoGame host issues and
/// rasterizes them into an RGBA buffer. No graphics device, no window, so a frame can be captured anywhere.
/// </summary>
public sealed class ImageRenderer : IRenderer
{
    private readonly ColorRgba[] _pixels;

    private Camera2D _camera;
    private int _clipX;
    private int _clipY;
    private int _clipWidth;
    private int _clipHeight;

    public ImageRenderer(int width, int height, in ColorRgba background)
    {
        ViewWidth = width;
        ViewHeight = height;
        _pixels = new ColorRgba[width * height];
        Array.Fill(_pixels, background);
        _clipWidth = width;
        _clipHeight = height;
        _camera = new Camera2D(Vec2.Zero, width, height);
    }

    public int ViewWidth { get; }
    public int ViewHeight { get; }

    public ReadOnlySpan<ColorRgba> Pixels => _pixels;

    public void SetCamera(in Camera2D camera) => _camera = camera;

    public void SetClip(int x, int y, int width, int height)
    {
        _clipX = x;
        _clipY = y;
        _clipWidth = Math.Max(0, width);
        _clipHeight = Math.Max(0, height);
    }

    public void ClearClip()
    {
        _clipX = 0;
        _clipY = 0;
        _clipWidth = ViewWidth;
        _clipHeight = ViewHeight;
    }

    public void FillScreen(int x, int y, int width, int height, in ColorRgba color)
    {
        if (color.A == 0 || width <= 0 || height <= 0) return;

        int x0 = Math.Max(x, _clipX);
        int y0 = Math.Max(y, _clipY);
        int x1 = Math.Min(x + width, _clipX + _clipWidth);
        int y1 = Math.Min(y + height, _clipY + _clipHeight);

        for (int py = y0; py < y1; py++)
            for (int px = x0; px < x1; px++)
                Blend(px, py, color);
    }

    public void FillWorld(in Vec2 topLeft, float width, float height, in ColorRgba color)
    {
        var a = _camera.WorldToScreen(topLeft);
        var b = _camera.WorldToScreen(new Vec2(topLeft.X + width, topLeft.Y + height));

        int left = (int)MathF.Round(MathF.Min(a.X, b.X));
        int top = (int)MathF.Round(MathF.Min(a.Y, b.Y));
        int w = (int)MathF.Round(MathF.Abs(b.X - a.X));
        int h = (int)MathF.Round(MathF.Abs(b.Y - a.Y));

        FillScreen(left, top, w, h, color);
    }

    public void DrawLineScreen(int x0, int y0, int x1, int y1, in ColorRgba color)
    {
        // Bresenham: one pixel wide, matching the host's rotated 1x1 sprite.
        int dx = Math.Abs(x1 - x0);
        int sx = x0 < x1 ? 1 : -1;
        int dy = -Math.Abs(y1 - y0);
        int sy = y0 < y1 ? 1 : -1;
        int error = dx + dy;

        while (true)
        {
            Blend(x0, y0, color);
            if (x0 == x1 && y0 == y1) break;

            int doubled = 2 * error;
            if (doubled >= dy)
            {
                error += dy;
                x0 += sx;
            }

            if (doubled <= dx)
            {
                error += dx;
                y0 += sy;
            }
        }
    }

    public void DrawSprite(SpriteId sprite, in Vec2 feet, float scale, bool flipX, bool flipY, in ColorRgba tint)
    {
        var def = SpriteArt.Get(sprite);
        var screen = _camera.WorldToScreen(feet);

        float factor = scale * _camera.Zoom;
        int width = Math.Max(1, (int)MathF.Round(def.Width * factor));
        int height = Math.Max(1, (int)MathF.Round(def.Height * factor));

        // Origin is the feet: bottom centre of the sprite.
        int left = (int)MathF.Round(screen.X - def.Width * 0.5f * factor);
        int top = (int)MathF.Round(screen.Y - def.Height * factor);

        for (int py = 0; py < height; py++)
        {
            int sy = (int)((long)py * def.Height / height);
            if (flipY) sy = def.Height - 1 - sy;

            for (int px = 0; px < width; px++)
            {
                int sx = (int)((long)px * def.Width / width);
                if (flipX) sx = def.Width - 1 - sx;

                var source = def.Pixels[sy * def.Width + sx];
                if (source.A == 0) continue;

                var color = new ColorRgba(
                    (byte)(source.R * tint.R / 255),
                    (byte)(source.G * tint.G / 255),
                    (byte)(source.B * tint.B / 255),
                    (byte)(source.A * tint.A / 255));

                Blend(left + px, top + py, color);
            }
        }
    }

    public void DrawText(string text, int x, int y, float scale, in ColorRgba color)
    {
        float cursor = x;

        for (int i = 0; i < text.Length; i++)
        {
            char character = char.ToUpperInvariant(text[i]);
            if (character != ' ' && GlyphFont.TryGetCell(character, out int cellX, out int cellY))
                DrawGlyph(cellX, cellY, (int)MathF.Round(cursor), y, scale, color);

            cursor += GlyphFont.Advance * scale;
        }
    }

    private void DrawGlyph(int cellX, int cellY, int x, int y, float scale, in ColorRgba color)
    {
        var atlas = GlyphFont.Atlas;
        int size = Math.Max(1, (int)MathF.Round(scale));

        for (int gy = 0; gy < GlyphFont.CellHeight; gy++)
        {
            for (int gx = 0; gx < GlyphFont.CellWidth; gx++)
            {
                int ax = cellX + gx;
                int ay = cellY + gy;
                if (ax >= atlas.Width || ay >= atlas.Height) continue;
                if (atlas.Pixels[ay * atlas.Width + ax].A == 0) continue;

                FillScreen(x + gx * size, y + gy * size, size, size, color);
            }
        }
    }

    private void Blend(int x, int y, in ColorRgba color)
    {
        if (x < _clipX || y < _clipY || x >= _clipX + _clipWidth || y >= _clipY + _clipHeight) return;
        if (x < 0 || y < 0 || x >= ViewWidth || y >= ViewHeight) return;

        int index = y * ViewWidth + x;
        if (color.A == 255)
        {
            _pixels[index] = color;
            return;
        }

        var destination = _pixels[index];
        int alpha = color.A;
        int inverse = 255 - alpha;

        _pixels[index] = new ColorRgba(
            (byte)((color.R * alpha + destination.R * inverse) / 255),
            (byte)((color.G * alpha + destination.G * inverse) / 255),
            (byte)((color.B * alpha + destination.B * inverse) / 255),
            255);
    }
}

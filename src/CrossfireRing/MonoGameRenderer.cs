using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using CrossfireRing.Core;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing;

/// <summary>
/// The only place that knows about MonoGame drawing. Everything is batched into a 640x360 render target so the
/// simulation can think in virtual pixels; the host point-scales that surface up to the window.
/// </summary>
public sealed class MonoGameRenderer : IRenderer
{
    private static readonly RasterizerState ScissorState = new()
    {
        CullMode = CullMode.None,
        ScissorTestEnable = true
    };

    private readonly GraphicsDevice _device;
    private readonly SpriteBatch _batch;
    private readonly PixelSprites _sprites;
    private readonly Texture2D _pixel;
    private readonly int _viewWidth;
    private readonly int _viewHeight;

    private Camera2D _camera;
    private Rectangle _scissor;
    private bool _open;

    public MonoGameRenderer(GraphicsDevice device, SpriteBatch batch, RenderTarget2D surface, PixelSprites sprites,
        int viewWidth, int viewHeight)
    {
        _device = device;
        _batch = batch;
        _sprites = sprites;
        _viewWidth = viewWidth;
        _viewHeight = viewHeight;

        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData(new[] { Color.White });

        _scissor = new Rectangle(0, 0, viewWidth, viewHeight);
        _camera = new Camera2D(Vec2.Zero, viewWidth, viewHeight);
        _ = surface;
    }

    public int ViewWidth => _viewWidth;
    public int ViewHeight => _viewHeight;

    public void Begin()
    {
        _device.ScissorRectangle = _scissor;
        _batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, ScissorState, null, Matrix.Identity);
        _open = true;
    }

    public void End()
    {
        if (!_open) return;
        _batch.End();
        _open = false;
    }

    public void SetCamera(in Camera2D camera) => _camera = camera;

    public void SetClip(int x, int y, int width, int height)
    {
        _scissor = new Rectangle(x, y, Math.Max(0, width), Math.Max(0, height));
        Restart();
    }

    public void ClearClip()
    {
        _scissor = new Rectangle(0, 0, _viewWidth, _viewHeight);
        Restart();
    }

    private void Restart()
    {
        if (_open) _batch.End();
        _open = false;
        Begin();
    }

    public void DrawSprite(SpriteId sprite, in Vec2 feet, float scale, bool flipX, bool flipY, in ColorRgba tint)
    {
        var texture = _sprites.Get(sprite);
        var screen = _camera.WorldToScreen(feet);

        var effects = SpriteEffects.None;
        if (flipX) effects |= SpriteEffects.FlipHorizontally;
        if (flipY) effects |= SpriteEffects.FlipVertically;

        var origin = new Vector2(texture.Width * 0.5f, texture.Height);
        _batch.Draw(texture, new Vector2(screen.X, screen.Y), null, ToColor(tint), 0f, origin,
            scale * _camera.Zoom, effects, 0f);
    }

    public void FillWorld(in Vec2 topLeft, float width, float height, in ColorRgba color)
    {
        var a = _camera.WorldToScreen(topLeft);
        var b = _camera.WorldToScreen(new Vec2(topLeft.X + width, topLeft.Y + height));

        int left = (int)MathF.Round(MathF.Min(a.X, b.X));
        int top = (int)MathF.Round(MathF.Min(a.Y, b.Y));
        int w = (int)MathF.Round(MathF.Abs(b.X - a.X));
        int h = (int)MathF.Round(MathF.Abs(b.Y - a.Y));
        if (w <= 0 || h <= 0) return;

        _batch.Draw(_pixel, new Rectangle(left, top, w, h), ToColor(color));
    }

    public void FillScreen(int x, int y, int width, int height, in ColorRgba color)
    {
        if (width <= 0 || height <= 0) return;
        _batch.Draw(_pixel, new Rectangle(x, y, width, height), ToColor(color));
    }

    public void DrawLineScreen(int x0, int y0, int x1, int y1, in ColorRgba color)
    {
        var delta = new Vector2(x1 - x0, y1 - y0);
        float length = delta.Length();
        if (length < 0.5f) return;

        float angle = MathF.Atan2(delta.Y, delta.X);
        _batch.Draw(_pixel, new Vector2(x0, y0), null, ToColor(color), angle, new Vector2(0f, 0.5f),
            new Vector2(length, 1f), SpriteEffects.None, 0f);
    }

    public void DrawText(string text, int x, int y, float scale, in ColorRgba color)
    {
        float cursor = x;
        var tint = ToColor(color);

        for (int i = 0; i < text.Length; i++)
        {
            char character = char.ToUpperInvariant(text[i]);
            if (character != ' ' && _sprites.TryGetGlyph(character, out var source))
                _batch.Draw(_sprites.FontAtlas, new Vector2(cursor, y), source, tint, 0f, Vector2.Zero, scale,
                    SpriteEffects.None, 0f);

            cursor += 6f * scale;
        }
    }

    private static Color ToColor(in ColorRgba color) => new(color.R, color.G, color.B, color.A);
}

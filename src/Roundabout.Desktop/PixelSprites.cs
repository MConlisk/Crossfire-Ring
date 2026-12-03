using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Roundabout.Core.Rendering;

namespace Roundabout.Desktop;

/// <summary>
/// All art is generated at runtime: no content pipeline, no binary assets, and the palette stays in one place.
/// Soldier sprites are greyscale so a team tint recolours them with their shading intact.
/// </summary>
public sealed class PixelSprites
{
    private static readonly Color Helmet = new(150, 150, 144);
    private static readonly Color HelmetDark = new(96, 96, 92);
    private static readonly Color Face = new(206, 190, 168);
    private static readonly Color Uniform = new(122, 126, 112);
    private static readonly Color UniformDark = new(88, 92, 84);
    private static readonly Color Vest = new(104, 106, 100);
    private static readonly Color Rifle = new(58, 58, 64);
    private static readonly Color RifleLight = new(112, 112, 120);
    private static readonly Color Boot = new(44, 44, 48);
    private static readonly Color Pack = new(74, 76, 68);

    private static readonly Dictionary<char, string> GlyphRows = new()
    {
        ['A'] = ".###./#...#/#...#/#####/#...#/#...#/#...#",
        ['B'] = "####./#...#/#...#/####./#...#/#...#/####.",
        ['C'] = ".###./#...#/#..../#..../#..../#...#/.###.",
        ['D'] = "####./#...#/#...#/#...#/#...#/#...#/####.",
        ['E'] = "#####/#..../#..../####./#..../#..../#####",
        ['F'] = "#####/#..../#..../####./#..../#..../#....",
        ['G'] = ".###./#...#/#..../#.###/#...#/#...#/.###.",
        ['H'] = "#...#/#...#/#...#/#####/#...#/#...#/#...#",
        ['I'] = "###../.#.../.#.../.#.../.#.../.#.../###..",
        ['J'] = "..###/...#./...#./...#./#..#./#..#./.##..",
        ['K'] = "#...#/#..#./#.#../##.../#.#../#..#./#...#",
        ['L'] = "#..../#..../#..../#..../#..../#..../#####",
        ['M'] = "#...#/##.##/#.#.#/#...#/#...#/#...#/#...#",
        ['N'] = "#...#/##..#/#.#.#/#..##/#...#/#...#/#...#",
        ['O'] = ".###./#...#/#...#/#...#/#...#/#...#/.###.",
        ['P'] = "####./#...#/#...#/####./#..../#..../#....",
        ['Q'] = ".###./#...#/#...#/#...#/#.#.#/#..#./.##.#",
        ['R'] = "####./#...#/#...#/####./#.#../#..#./#...#",
        ['S'] = ".####/#..../#..../.###./....#/....#/####.",
        ['T'] = "#####/..#../..#../..#../..#../..#../..#..",
        ['U'] = "#...#/#...#/#...#/#...#/#...#/#...#/.###.",
        ['V'] = "#...#/#...#/#...#/#...#/#...#/.#.#./..#..",
        ['W'] = "#...#/#...#/#...#/#.#.#/#.#.#/##.##/#...#",
        ['X'] = "#...#/#...#/.#.#./..#../.#.#./#...#/#...#",
        ['Y'] = "#...#/#...#/.#.#./..#../..#../..#../..#..",
        ['Z'] = "#####/....#/...#./..#../.#.../#..../#####",
        ['0'] = ".###./#...#/#..##/#.#.#/##..#/#...#/.###.",
        ['1'] = "..#../.##../..#../..#../..#../..#../.###.",
        ['2'] = ".###./#...#/....#/...#./..#../.#.../#####",
        ['3'] = "####./....#/....#/.###./....#/....#/####.",
        ['4'] = "...#./..##./.#.#./#..#./#####/...#./...#.",
        ['5'] = "#####/#..../####./....#/....#/#...#/.###.",
        ['6'] = ".###./#..../#..../####./#...#/#...#/.###.",
        ['7'] = "#####/....#/...#./..#../.#.../.#.../.#...",
        ['8'] = ".###./#...#/#...#/.###./#...#/#...#/.###.",
        ['9'] = ".###./#...#/#...#/.####/....#/....#/.###.",
        [' '] = "...../...../...../...../...../...../.....",
        ['-'] = "...../...../...../#####/...../...../.....",
        ['/'] = "....#/...#./...#./..#../.#.../.#.../#....",
        [':'] = "...../..#../..#../...../..#../..#../.....",
        ['.'] = "...../...../...../...../...../..##./..##.",
        ['['] = ".###./.#.../.#.../.#.../.#.../.#.../.###.",
        [']'] = "###../..#../..#../..#../..#../..#../###..",
        ['?'] = ".###./#...#/....#/...#./..#../...../..#..",
        ['('] = "..#../.#.../.#.../.#.../.#.../.#.../..#..",
        [')'] = "..#../...#./...#./...#./...#./...#./..#..",
        ['!'] = "..#../..#../..#../..#../..#../...../..#..",
        ['+'] = "...../..#../..#../#####/..#../..#../.....",
        ['<'] = "...#./..#../.#.../#..../.#.../..#../...#.",
        ['>'] = ".#.../..#../...#./....#/...#./..#../.#...",
        ['%'] = "#...#/...#./..#../.#.../..#../.#.../#...#"
    };

    private readonly Dictionary<SpriteId, Texture2D> _sprites = new();
    private readonly Dictionary<char, Rectangle> _glyphs = new();
    private readonly Texture2D _pixel;

    public PixelSprites(GraphicsDevice device)
    {
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData(new[] { Color.White });

        _sprites[SpriteId.SoldierIdle] = BuildSoldier(device, 3);
        _sprites[SpriteId.SoldierRunA] = BuildSoldier(device, 0);
        _sprites[SpriteId.SoldierRunB] = BuildSoldier(device, 1);
        _sprites[SpriteId.SoldierRunC] = BuildSoldier(device, 2);
        _sprites[SpriteId.SoldierRunD] = BuildSoldier(device, 3);
        _sprites[SpriteId.SoldierAim] = BuildSoldier(device, 4);
        _sprites[SpriteId.SoldierSniper] = BuildSniper(device);
        _sprites[SpriteId.FlagRed] = BuildFlag(device, new Color(198, 66, 62));
        _sprites[SpriteId.FlagBlue] = BuildFlag(device, new Color(66, 110, 200));
        _sprites[SpriteId.Bullet] = _pixel;
        _sprites[SpriteId.MuzzleFlash] = _pixel;

        BuildFont(device);
    }

    public Texture2D FontAtlas { get; private set; } = null!;

    public Texture2D Get(SpriteId sprite) => _sprites.TryGetValue(sprite, out var texture) ? texture : _pixel;

    public bool TryGetGlyph(char character, out Rectangle source) => _glyphs.TryGetValue(character, out source);

    private static Texture2D BuildSoldier(GraphicsDevice device, int frame)
    {
        var canvas = new PixelCanvas(16, 28);

        canvas.Rect(2, 10, 3, 8, Pack);              // backpack
        canvas.Rect(4, 9, 8, 10, Uniform);           // torso
        canvas.Rect(4, 9, 8, 2, UniformDark);        // shoulder shading
        canvas.Rect(5, 12, 5, 5, Vest);              // plate carrier
        canvas.Rect(5, 5, 6, 5, Face);               // head
        canvas.Rect(5, 4, 6, 2, HelmetDark);         // brow
        canvas.Rect(4, 1, 7, 4, Helmet);             // helmet
        canvas.Rect(4, 4, 7, 1, HelmetDark);         // helmet rim
        canvas.Rect(6, 0, 2, 1, HelmetDark);         // mount

        if (frame == 4)
        {
            canvas.Rect(8, 12, 5, 3, Uniform);       // aiming arm
            canvas.Rect(9, 14, 7, 2, Rifle);
            canvas.Rect(9, 13, 3, 1, RifleLight);
            canvas.Rect(5, 19, 3, 6, UniformDark);
            canvas.Rect(9, 19, 3, 6, UniformDark);
            canvas.Rect(4, 24, 4, 3, Boot);
            canvas.Rect(9, 24, 4, 3, Boot);
            return canvas.ToTexture(device);
        }

        canvas.Rect(8, 12, 5, 3, Uniform);           // arm
        canvas.Rect(9, 14, 7, 2, Rifle);             // rifle
        canvas.Rect(9, 13, 3, 1, RifleLight);        // optic
        canvas.Rect(10, 16, 2, 2, Uniform);          // support hand

        switch (frame)
        {
            case 0:
                canvas.Rect(4, 19, 3, 6, UniformDark);
                canvas.Rect(9, 19, 3, 5, Uniform);
                canvas.Rect(3, 24, 4, 3, Boot);
                canvas.Rect(9, 23, 4, 3, Boot);
                break;
            case 1:
                canvas.Rect(5, 19, 3, 6, UniformDark);
                canvas.Rect(8, 19, 3, 6, Uniform);
                canvas.Rect(4, 24, 4, 3, Boot);
                canvas.Rect(8, 24, 4, 3, Boot);
                break;
            case 2:
                canvas.Rect(6, 19, 3, 6, UniformDark);
                canvas.Rect(10, 19, 3, 5, Uniform);
                canvas.Rect(5, 24, 4, 3, Boot);
                canvas.Rect(10, 23, 4, 3, Boot);
                break;
            default:
                canvas.Rect(5, 19, 3, 7, UniformDark);
                canvas.Rect(9, 19, 3, 7, Uniform);
                canvas.Rect(4, 25, 4, 3, Boot);
                canvas.Rect(9, 25, 4, 3, Boot);
                break;
        }

        return canvas.ToTexture(device);
    }

    private static Texture2D BuildSniper(GraphicsDevice device)
    {
        var canvas = new PixelCanvas(24, 14);
        canvas.Rect(2, 8, 12, 5, Uniform);       // prone torso
        canvas.Rect(2, 6, 4, 3, Pack);           // pack
        canvas.Rect(12, 7, 4, 4, Face);          // head
        canvas.Rect(11, 5, 6, 3, Helmet);        // helmet
        canvas.Rect(15, 8, 9, 2, Rifle);         // long rifle
        canvas.Rect(16, 6, 4, 2, RifleLight);    // scope
        canvas.Rect(4, 12, 14, 3, UniformDark);  // legs
        canvas.Rect(18, 12, 4, 2, Boot);
        return canvas.ToTexture(device);
    }

    private static Texture2D BuildFlag(GraphicsDevice device, Color cloth)
    {
        var canvas = new PixelCanvas(14, 20);
        canvas.Rect(1, 0, 2, 20, new Color(70, 70, 76));
        canvas.Rect(3, 1, 10, 8, cloth);
        canvas.Rect(3, 1, 10, 2, new Color(
            (byte)Math.Min(255, cloth.R + 40),
            (byte)Math.Min(255, cloth.G + 40),
            (byte)Math.Min(255, cloth.B + 40)));
        canvas.Rect(3, 8, 6, 1, new Color(40, 40, 46));
        return canvas.ToTexture(device);
    }

    private void BuildFont(GraphicsDevice device)
    {
        const int cellWidth = 6;
        const int cellHeight = 8;
        const int columns = 16;

        int rows = (GlyphRows.Count + columns - 1) / columns;
        var canvas = new PixelCanvas(columns * cellWidth, rows * cellHeight);
        int index = 0;

        foreach (var (character, pattern) in GlyphRows)
        {
            int cellX = (index % columns) * cellWidth;
            int cellY = (index / columns) * cellHeight;
            var lines = pattern.Split('/');

            for (int y = 0; y < lines.Length && y < cellHeight; y++)
            {
                for (int x = 0; x < lines[y].Length; x++)
                {
                    if (lines[y][x] != '#') continue;
                    canvas.Set(cellX + x, cellY + y, Color.White);
                }
            }

            _glyphs[character] = new Rectangle(cellX, cellY, cellWidth, cellHeight);
            index++;
        }

        FontAtlas = canvas.ToTexture(device);
    }
}

internal sealed class PixelCanvas
{
    public readonly int Width;
    public readonly int Height;
    public readonly Color[] Pixels;

    public PixelCanvas(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new Color[width * height];
    }

    public void Set(int x, int y, Color color)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        Pixels[y * Width + x] = color;
    }

    public void Rect(int x, int y, int width, int height, Color color)
    {
        for (int py = y; py < y + height; py++)
            for (int px = x; px < x + width; px++)
                Set(px, py, color);
    }

    public Texture2D ToTexture(GraphicsDevice device)
    {
        var texture = new Texture2D(device, Width, Height);
        texture.SetData(Pixels);
        return texture;
    }
}

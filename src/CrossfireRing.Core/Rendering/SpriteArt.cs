namespace CrossfireRing.Core.Rendering;

/// <summary>Device-agnostic bitmap: the MonoGame host uploads it to a texture, the software renderer blits it directly.</summary>
public sealed class SpriteDef
{
    public readonly int Width;
    public readonly int Height;
    public readonly ColorRgba[] Pixels;

    public SpriteDef(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new ColorRgba[width * height];
    }

    public void Set(int x, int y, in ColorRgba color)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height) return;
        Pixels[y * Width + x] = color;
    }

    public void Rect(int x, int y, int width, int height, in ColorRgba color)
    {
        for (int py = y; py < y + height; py++)
            for (int px = x; px < x + width; px++)
                Set(px, py, color);
    }
}

/// <summary>
/// All art is generated from code, so there is no content pipeline. It lives here rather than in a host project
/// because two very different renderers consume it: MonoGame textures and the headless PNG rasterizer.
/// Soldier sprites are greyscale so a team tint recolours them with their shading intact.
/// </summary>
public static class SpriteArt
{
    private static readonly ColorRgba Helmet = new(150, 150, 144);
    private static readonly ColorRgba HelmetDark = new(96, 96, 92);
    private static readonly ColorRgba Face = new(206, 190, 168);
    private static readonly ColorRgba Uniform = new(122, 126, 112);
    private static readonly ColorRgba UniformDark = new(88, 92, 84);
    private static readonly ColorRgba Vest = new(104, 106, 100);
    private static readonly ColorRgba Rifle = new(58, 58, 64);
    private static readonly ColorRgba RifleLight = new(112, 112, 120);
    private static readonly ColorRgba Boot = new(44, 44, 48);
    private static readonly ColorRgba Pack = new(74, 76, 68);

    private static readonly ColorRgba FlagPole = new(70, 70, 76);
    private static readonly ColorRgba FlagStripe = new(40, 40, 46);

    private static readonly Dictionary<SpriteId, SpriteDef> Sprites = Build();

    public static SpriteDef Get(SpriteId sprite) => Sprites.TryGetValue(sprite, out var def) ? def : Sprites[SpriteId.Bullet];

    private static Dictionary<SpriteId, SpriteDef> Build()
    {
        var pixel = new SpriteDef(1, 1);
        pixel.Set(0, 0, ColorRgba.White);

        return new Dictionary<SpriteId, SpriteDef>
        {
            [SpriteId.SoldierIdle] = Soldier(3),
            [SpriteId.SoldierRunA] = Soldier(0),
            [SpriteId.SoldierRunB] = Soldier(1),
            [SpriteId.SoldierRunC] = Soldier(2),
            [SpriteId.SoldierRunD] = Soldier(3),
            [SpriteId.SoldierAim] = Soldier(4),
            [SpriteId.SoldierSniper] = Sniper(),
            [SpriteId.FlagRed] = Flag(ColorRgba.Red),
            [SpriteId.FlagBlue] = Flag(ColorRgba.Blue),
            [SpriteId.Bullet] = pixel,
            [SpriteId.MuzzleFlash] = pixel
        };
    }

    private static SpriteDef Soldier(int frame)
    {
        var canvas = new SpriteDef(16, 28);

        canvas.Rect(2, 10, 3, 8, Pack);          // backpack
        canvas.Rect(4, 9, 8, 10, Uniform);       // torso
        canvas.Rect(4, 9, 8, 2, UniformDark);    // shoulder shading
        canvas.Rect(5, 12, 5, 5, Vest);          // plate carrier
        canvas.Rect(5, 5, 6, 5, Face);           // head
        canvas.Rect(5, 4, 6, 2, HelmetDark);     // brow
        canvas.Rect(4, 1, 7, 4, Helmet);         // helmet
        canvas.Rect(4, 4, 7, 1, HelmetDark);     // helmet rim
        canvas.Rect(6, 0, 2, 1, HelmetDark);     // mount

        if (frame == 4)
        {
            canvas.Rect(8, 12, 5, 3, Uniform);   // aiming arm
            canvas.Rect(9, 14, 7, 2, Rifle);
            canvas.Rect(9, 13, 3, 1, RifleLight);
            canvas.Rect(5, 19, 3, 6, UniformDark);
            canvas.Rect(9, 19, 3, 6, UniformDark);
            canvas.Rect(4, 24, 4, 3, Boot);
            canvas.Rect(9, 24, 4, 3, Boot);
            return canvas;
        }

        canvas.Rect(8, 12, 5, 3, Uniform);       // arm
        canvas.Rect(9, 14, 7, 2, Rifle);         // rifle
        canvas.Rect(9, 13, 3, 1, RifleLight);    // optic
        canvas.Rect(10, 16, 2, 2, Uniform);      // support hand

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

        return canvas;
    }

    private static SpriteDef Sniper()
    {
        var canvas = new SpriteDef(24, 14);
        canvas.Rect(2, 8, 12, 5, Uniform);       // prone torso
        canvas.Rect(2, 6, 4, 3, Pack);           // pack
        canvas.Rect(12, 7, 4, 4, Face);          // head
        canvas.Rect(11, 5, 6, 3, Helmet);        // helmet
        canvas.Rect(15, 8, 9, 2, Rifle);         // long rifle
        canvas.Rect(16, 6, 4, 2, RifleLight);    // scope
        canvas.Rect(4, 12, 14, 3, UniformDark);  // legs
        canvas.Rect(18, 12, 4, 2, Boot);
        return canvas;
    }

    private static SpriteDef Flag(in ColorRgba cloth)
    {
        var canvas = new SpriteDef(14, 20);
        canvas.Rect(1, 0, 2, 20, FlagPole);
        canvas.Rect(3, 1, 10, 8, cloth);
        canvas.Rect(3, 1, 10, 2, new ColorRgba(
            (byte)Math.Min(255, cloth.R + 40),
            (byte)Math.Min(255, cloth.G + 40),
            (byte)Math.Min(255, cloth.B + 40)));
        canvas.Rect(3, 8, 6, 1, FlagStripe);
        return canvas;
    }
}

/// <summary>5x7 bitmap font laid out in a 6x8 grid per cell, generated once and shared by both renderers.</summary>
public static class GlyphFont
{
    public const int CellWidth = 6;
    public const int CellHeight = 8;
    public const int Advance = 6;

    private static readonly Dictionary<char, string> Rows = new()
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

    private static readonly Dictionary<char, (int X, int Y)> Cells = new();

    /// <summary>Every character the atlas contains, sorted, for tools that need to enumerate the font.</summary>
    public static readonly char[] Characters = Rows.Keys.OrderBy(character => character).ToArray();

    public static readonly SpriteDef Atlas = BuildAtlas();

    public static bool TryGetCell(char character, out int x, out int y)
    {
        if (Cells.TryGetValue(char.ToUpperInvariant(character), out var cell))
        {
            x = cell.X;
            y = cell.Y;
            return true;
        }

        x = 0;
        y = 0;
        return false;
    }

    private static SpriteDef BuildAtlas()
    {
        const int columns = 16;
        int rows = (Rows.Count + columns - 1) / columns;
        var atlas = new SpriteDef(columns * CellWidth, rows * CellHeight);
        int index = 0;

        foreach (var (character, pattern) in Rows)
        {
            int cellX = (index % columns) * CellWidth;
            int cellY = (index / columns) * CellHeight;
            var lines = pattern.Split('/');

            for (int y = 0; y < lines.Length && y < CellHeight; y++)
                for (int x = 0; x < lines[y].Length; x++)
                    if (lines[y][x] == '#')
                        atlas.Set(cellX + x, cellY + y, ColorRgba.White);

            Cells[character] = (cellX, cellY);
            index++;
        }

        return atlas;
    }
}

using System.IO.Compression;
using CrossfireRing.Core.Rendering;

namespace CrossfireRing.Headless;

/// <summary>
/// Minimal PNG encoder: 8-bit RGBA, no interlacing, zlib from the BCL. Keeps the harness free of image libraries.
/// </summary>
public static class PngWriter
{
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void Save(string path, int width, int height, ReadOnlySpan<ColorRgba> pixels, int scale = 1)
    {
        scale = Math.Max(1, scale);

        int outputWidth = width * scale;
        int outputHeight = height * scale;
        var raw = new byte[(outputWidth * 4 + 1) * outputHeight];

        int offset = 0;
        for (int y = 0; y < outputHeight; y++)
        {
            raw[offset++] = 0; // filter: none
            int sourceRow = (y / scale) * width;

            for (int x = 0; x < outputWidth; x++)
            {
                var color = pixels[sourceRow + x / scale];
                raw[offset++] = color.R;
                raw[offset++] = color.G;
                raw[offset++] = color.B;
                raw[offset++] = color.A;
            }
        }

        byte[] compressed;
        using (var buffer = new MemoryStream())
        {
            using (var deflate = new ZLibStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
                deflate.Write(raw, 0, raw.Length);

            compressed = buffer.ToArray();
        }

        string? directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        using var stream = File.Create(path);
        stream.Write(Signature);

        var header = new byte[13];
        WriteBigEndian(header, 0, (uint)outputWidth);
        WriteBigEndian(header, 4, (uint)outputHeight);
        header[8] = 8;  // bit depth
        header[9] = 6;  // colour type: RGBA
        WriteChunk(stream, "IHDR", header);
        WriteChunk(stream, "IDAT", compressed);
        WriteChunk(stream, "IEND", ReadOnlySpan<byte>.Empty);
    }

    private static void WriteChunk(Stream stream, string type, ReadOnlySpan<byte> data)
    {
        Span<byte> header = stackalloc byte[8];
        WriteBigEndian(header, 0, (uint)data.Length);
        for (int i = 0; i < 4; i++) header[4 + i] = (byte)type[i];

        stream.Write(header);
        stream.Write(data);

        uint crc = 0xFFFFFFFFu;
        for (int i = 4; i < header.Length; i++) crc = CrcTable[(crc ^ header[i]) & 0xFF] ^ (crc >> 8);
        foreach (var value in data) crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        crc ^= 0xFFFFFFFFu;

        Span<byte> checksum = stackalloc byte[4];
        WriteBigEndian(checksum, 0, crc);
        stream.Write(checksum);
    }

    private static void WriteBigEndian(Span<byte> destination, int offset, uint value)
    {
        destination[offset] = (byte)(value >> 24);
        destination[offset + 1] = (byte)(value >> 16);
        destination[offset + 2] = (byte)(value >> 8);
        destination[offset + 3] = (byte)value;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];

        for (uint index = 0; index < 256; index++)
        {
            uint value = index;
            for (int bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;

            table[index] = value;
        }

        return table;
    }
}

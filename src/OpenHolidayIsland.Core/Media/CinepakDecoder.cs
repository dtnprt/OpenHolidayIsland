using System.Buffers.Binary;
using OpenHolidayIsland.Core.Graphics;

namespace OpenHolidayIsland.Core.Media;

/// <summary>
/// Decoder for the Cinepak ("cvid") video of the original films. Frames build on each other, so they
/// have to be decoded in order into the same decoder instance.
/// </summary>
public sealed class CinepakDecoder
{
    private const int MaxStrips = 32;
    private const int EntrySize = 12; // 4 RGB pixels

    private readonly List<(byte[] V4, byte[] V1)> _codebooks = [];

    public CinepakDecoder(int width, int height)
    {
        if (width <= 0 || height <= 0 || width > 2048 || height > 2048)
        {
            throw new InvalidDataException($"Unreasonable video size {width}x{height}.");
        }

        Frame = new RgbaImage(width, height);
        for (var i = 3; i < Frame.Pixels.Length; i += 4)
        {
            Frame.Pixels[i] = 255;
        }
    }

    /// <summary>The picture after the last decoded frame.</summary>
    public RgbaImage Frame { get; }

    public void Decode(ReadOnlySpan<byte> data)
    {
        if (data.Length < 10)
        {
            return; // empty chunk: the picture stays
        }

        var flags = data[0];
        var strips = Math.Min(MaxStrips, (int)BinaryPrimitives.ReadUInt16BigEndian(data[8..]));
        var offset = 10;
        var bottom = 0;
        for (var strip = 0; strip < strips && offset + 12 <= data.Length; strip++)
        {
            var size = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 2)..]);
            int y0 = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 4)..]);
            int x0 = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 6)..]);
            int y1 = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 8)..]);
            int x1 = BinaryPrimitives.ReadUInt16BigEndian(data[(offset + 10)..]);
            if (y0 == 0)
            {
                y0 = bottom;
                y1 += bottom;
            }

            bottom = y1;
            if (size < 12)
            {
                return;
            }

            while (_codebooks.Count <= strip)
            {
                _codebooks.Add((new byte[256 * EntrySize], new byte[256 * EntrySize]));
            }

            if (strip > 0 && (flags & 1) == 0)
            {
                _codebooks[strip - 1].V4.CopyTo(_codebooks[strip].V4, 0);
                _codebooks[strip - 1].V1.CopyTo(_codebooks[strip].V1, 0);
            }

            var end = Math.Min(data.Length, offset + size);
            DecodeStrip(data[(offset + 12)..end], _codebooks[strip], x0, y0, x1, y1);
            offset = end;
        }
    }

    private void DecodeStrip(ReadOnlySpan<byte> data, (byte[] V4, byte[] V1) books, int x0, int y0, int x1, int y1)
    {
        var offset = 0;
        while (offset + 4 <= data.Length)
        {
            var id = data[offset];
            var size = (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
            if (size < 4)
            {
                return;
            }

            var body = data[(offset + 4)..Math.Min(data.Length, offset + size)];
            if (id is >= 0x20 and <= 0x27)
            {
                ReadCodebook(body, (id & 0x02) != 0 ? books.V1 : books.V4, (id & 0x01) != 0, (id & 0x04) != 0);
            }
            else if (id is 0x30 or 0x31 or 0x32)
            {
                DecodeVectors(body, id, books, x0, y0, x1, y1);
                return;
            }

            offset += size;
        }
    }

    private static void ReadCodebook(ReadOnlySpan<byte> data, byte[] book, bool selective, bool grey)
    {
        var offset = 0;
        var length = grey ? 4 : 6;
        uint mask = 0;
        for (var index = 0; index < 256; index++)
        {
            if (selective)
            {
                if ((index & 31) == 0)
                {
                    if (offset + 4 > data.Length)
                    {
                        return;
                    }

                    mask = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
                    offset += 4;
                }

                if ((mask & (0x80000000u >> (index & 31))) == 0)
                {
                    continue;
                }
            }

            if (offset + length > data.Length)
            {
                return;
            }

            int u = grey ? 0 : (sbyte)data[offset + 4];
            int v = grey ? 0 : (sbyte)data[offset + 5];
            for (var p = 0; p < 4; p++)
            {
                int y = data[offset + p];
                var target = (index * EntrySize) + (p * 3);
                book[target] = Clamp(y + (v * 2));
                book[target + 1] = Clamp(y - (u / 2) - v);
                book[target + 2] = Clamp(y + (u * 2));
            }

            offset += length;
        }
    }

    private void DecodeVectors(ReadOnlySpan<byte> data, int id, (byte[] V4, byte[] V1) books, int x0, int y0, int x1, int y1)
    {
        var offset = 0;
        uint mask = 0;
        var bits = 0;
        for (var y = y0; y < y1; y += 4)
        {
            for (var x = x0; x < x1; x += 4)
            {
                var four = false;
                if (id == 0x31)
                {
                    if (!NextBit(data, ref offset, ref mask, ref bits, out var coded))
                    {
                        return;
                    }

                    if (!coded)
                    {
                        continue;
                    }
                }

                if (id != 0x32 && !NextBit(data, ref offset, ref mask, ref bits, out four))
                {
                    return;
                }

                if (four)
                {
                    if (offset + 4 > data.Length)
                    {
                        return;
                    }

                    for (var q = 0; q < 4; q++)
                    {
                        var entry = data[offset++] * EntrySize;
                        for (var p = 0; p < 4; p++)
                        {
                            Set(x + (2 * (q & 1)) + (p & 1), y + (2 * (q >> 1)) + (p >> 1), books.V4, entry + (p * 3));
                        }
                    }
                }
                else
                {
                    if (offset >= data.Length)
                    {
                        return;
                    }

                    var entry = data[offset++] * EntrySize;
                    for (var dy = 0; dy < 4; dy++)
                    {
                        for (var dx = 0; dx < 4; dx++)
                        {
                            Set(x + dx, y + dy, books.V1, entry + ((((dy >> 1) * 2) + (dx >> 1)) * 3));
                        }
                    }
                }
            }
        }
    }

    private static bool NextBit(ReadOnlySpan<byte> data, ref int offset, ref uint mask, ref int bits, out bool value)
    {
        value = false;
        if (bits == 0)
        {
            if (offset + 4 > data.Length)
            {
                return false;
            }

            mask = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
            offset += 4;
            bits = 32;
        }

        value = (mask & 0x80000000u) != 0;
        mask <<= 1;
        bits--;
        return true;
    }

    private void Set(int x, int y, byte[] book, int source)
    {
        if (x < Frame.Width && y < Frame.Height)
        {
            var target = ((y * Frame.Width) + x) * 4;
            Frame.Pixels[target] = book[source];
            Frame.Pixels[target + 1] = book[source + 1];
            Frame.Pixels[target + 2] = book[source + 2];
        }
    }

    private static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);
}

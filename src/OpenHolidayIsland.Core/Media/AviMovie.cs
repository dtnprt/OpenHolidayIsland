using System.Buffers.Binary;
using System.Text;

namespace OpenHolidayIsland.Core.Media;

/// <summary>The video frames and the decoded sound track of an original film (Cinepak + PCM or MS ADPCM).</summary>
public sealed class AviMovie
{
    private AviMovie(int width, int height, double frameRate, IReadOnlyList<ReadOnlyMemory<byte>> frames, PcmAudio? audio)
    {
        Width = width;
        Height = height;
        FrameRate = frameRate;
        Frames = frames;
        Audio = audio;
    }

    public int Width { get; }

    public int Height { get; }

    public double FrameRate { get; }

    public IReadOnlyList<ReadOnlyMemory<byte>> Frames { get; }

    public PcmAudio? Audio { get; }

    public double Duration => Frames.Count / FrameRate;

    public static AviMovie Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        var file = buffer.ToArray();
        if (file.Length < 12 || Id(file, 0) != "RIFF" || Id(file, 8) != "AVI ")
        {
            throw new InvalidDataException("Not an AVI file.");
        }

        var info = new Header();
        Walk(file, 12, file.Length, info);
        if (info.Width == 0 || info.Codec is not "cvid")
        {
            throw new InvalidDataException($"Unsupported video codec '{info.Codec}'.");
        }

        return new AviMovie(info.Width, info.Height, info.FrameRate > 0 ? info.FrameRate : 10, info.Frames, DecodeAudio(info));
    }

    private sealed class Header
    {
        public int Width;
        public int Height;
        public double FrameRate;
        public string Codec = string.Empty;
        public string StreamType = string.Empty;
        public int AudioFormat;
        public int Channels;
        public int SampleRate;
        public int BlockAlign;
        public int BitsPerSample;
        public readonly List<ReadOnlyMemory<byte>> Frames = [];
        public readonly MemoryStream Sound = new();
    }

    private static void Walk(byte[] file, int start, int end, Header info)
    {
        var offset = start;
        while (offset + 8 <= end)
        {
            var id = Id(file, offset);
            var size = (int)Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(offset + 4)), (uint)(end - offset - 8));
            var body = offset + 8;
            if (id == "LIST" && size >= 4)
            {
                Walk(file, body + 4, body + size, info);
            }
            else if (id == "strh" && size >= 28)
            {
                info.StreamType = Id(file, body);
                if (info.StreamType == "vids")
                {
                    var scale = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(body + 20));
                    var rate = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(body + 24));
                    info.FrameRate = scale == 0 ? 0 : (double)rate / scale;
                }
            }
            else if (id == "strf" && info.StreamType == "vids" && size >= 20)
            {
                info.Width = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(body + 4));
                info.Height = Math.Abs(BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(body + 8)));
                info.Codec = Id(file, body + 16).ToLowerInvariant();
            }
            else if (id == "strf" && info.StreamType == "auds" && size >= 16)
            {
                info.AudioFormat = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body));
                info.Channels = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body + 2));
                info.SampleRate = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(body + 4));
                info.BlockAlign = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body + 12));
                info.BitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body + 14));
            }
            else if (id is "00dc" or "00db")
            {
                info.Frames.Add(file.AsMemory(body, size));
            }
            else if (id == "01wb")
            {
                info.Sound.Write(file, body, size);
            }

            offset = body + size + (size & 1);
        }
    }

    private static string Id(byte[] file, int offset) => Encoding.ASCII.GetString(file, offset, 4);

    private static PcmAudio? DecodeAudio(Header info)
    {
        var data = info.Sound.ToArray();
        if (data.Length == 0 || info.Channels is not (1 or 2))
        {
            return null;
        }

        if (info.AudioFormat == 2 && info.BlockAlign > 7 * info.Channels)
        {
            return new PcmAudio(MsAdpcm.Decode(data, info.Channels, info.BlockAlign), info.SampleRate, info.Channels);
        }

        if (info.AudioFormat != 1)
        {
            return null;
        }

        short[] samples;
        if (info.BitsPerSample == 8)
        {
            samples = data.Select(b => (short)((b - 128) << 8)).ToArray();
        }
        else
        {
            samples = new short[data.Length / 2];
            Buffer.BlockCopy(data, 0, samples, 0, samples.Length * 2);
        }

        return new PcmAudio(samples, info.SampleRate, info.Channels);
    }
}

/// <summary>Microsoft ADPCM (WAVE format 2) with the standard coefficient table.</summary>
public static class MsAdpcm
{
    private static readonly int[] Adaptation = [230, 230, 230, 230, 307, 409, 512, 614, 768, 614, 512, 409, 307, 230, 230, 230];
    private static readonly int[] First = [256, 512, 0, 192, 240, 460, 392];
    private static readonly int[] Second = [0, -256, 0, 64, 0, -208, -232];

    public static short[] Decode(ReadOnlySpan<byte> data, int channels, int blockAlign)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(channels, 2);
        var result = new List<short>();
        Span<int> predictor = stackalloc int[2];
        Span<int> delta = stackalloc int[2];
        Span<int> one = stackalloc int[2];
        Span<int> two = stackalloc int[2];
        for (var start = 0; start + (7 * channels) <= data.Length; start += blockAlign)
        {
            var block = data.Slice(start, Math.Min(blockAlign, data.Length - start));
            var offset = 0;
            for (var c = 0; c < channels; c++)
            {
                predictor[c] = Math.Min(6, (int)block[offset++]);
            }

            for (var c = 0; c < channels; c++, offset += 2)
            {
                delta[c] = BinaryPrimitives.ReadInt16LittleEndian(block[offset..]);
            }

            for (var c = 0; c < channels; c++, offset += 2)
            {
                one[c] = BinaryPrimitives.ReadInt16LittleEndian(block[offset..]);
            }

            for (var c = 0; c < channels; c++, offset += 2)
            {
                two[c] = BinaryPrimitives.ReadInt16LittleEndian(block[offset..]);
            }

            for (var c = 0; c < channels; c++)
            {
                result.Add((short)two[c]);
            }

            for (var c = 0; c < channels; c++)
            {
                result.Add((short)one[c]);
            }

            var channel = 0;
            for (; offset < block.Length; offset++)
            {
                for (var half = 0; half < 2; half++)
                {
                    var nibble = half == 0 ? block[offset] >> 4 : block[offset] & 0x0f;
                    var signed = nibble >= 8 ? nibble - 16 : nibble;
                    var p = predictor[channel];
                    var sample = (((one[channel] * First[p]) + (two[channel] * Second[p])) / 256) + (signed * delta[channel]);
                    sample = Math.Clamp(sample, short.MinValue, short.MaxValue);
                    two[channel] = one[channel];
                    one[channel] = sample;
                    delta[channel] = Math.Max(16, Adaptation[nibble] * delta[channel] / 256);
                    result.Add((short)sample);
                    channel = (channel + 1) % channels;
                }
            }
        }

        return [.. result];
    }
}

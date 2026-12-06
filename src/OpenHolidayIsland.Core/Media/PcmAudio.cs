namespace OpenHolidayIsland.Core.Media;

/// <summary>Signed 16-bit PCM, interleaved.</summary>
public sealed record PcmAudio(short[] Samples, int SampleRate, int Channels)
{
    /// <summary>Decodes an uncompressed 8 or 16 bit WAVE file (the format of all original sound effects).</summary>
    public static PcmAudio ReadWave(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var header = WaveFileHeaderReader.Read(source);
        if (header.FormatTag != 1 || header.BitsPerSample is not (8 or 16) || header.ChannelCount is not (1 or 2))
        {
            throw new InvalidDataException($"Unsupported WAVE format {header.FormatTag}/{header.BitsPerSample} bit.");
        }

        source.Position = header.FirstDataOffset;
        var bytes = new byte[(int)Math.Min((long)header.DataSize, source.Length - source.Position)];
        source.ReadExactly(bytes);
        short[] samples;
        if (header.BitsPerSample == 8)
        {
            samples = new short[bytes.Length];
            for (var i = 0; i < bytes.Length; i++)
            {
                samples[i] = (short)((bytes[i] - 128) << 8);
            }
        }
        else
        {
            samples = new short[bytes.Length / 2];
            Buffer.BlockCopy(bytes, 0, samples, 0, samples.Length * 2);
        }

        return new PcmAudio(samples, (int)header.SampleRate, header.ChannelCount);
    }
}

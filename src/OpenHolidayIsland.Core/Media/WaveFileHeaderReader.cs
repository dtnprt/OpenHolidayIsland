using System.Text;

namespace OpenHolidayIsland.Core.Media;

public sealed record WaveFileHeader(
    ushort FormatTag,
    ushort ChannelCount,
    uint SampleRate,
    uint ByteRate,
    ushort BlockAlign,
    ushort BitsPerSample,
    ulong DataSize,
    long FirstDataOffset,
    uint RiffSize,
    bool RiffSizeIncludesOuterHeader,
    bool HasLegacyInfoListSize,
    IReadOnlyList<string> InfoChunkIds)
{
    public TimeSpan? Duration =>
        ByteRate == 0 ? null : TimeSpan.FromSeconds((double)DataSize / ByteRate);
}

public static class WaveFileHeaderReader
{
    public static WaveFileHeader Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanSeek)
        {
            throw new ArgumentException("Wave stream must be seekable.", nameof(source));
        }

        var riff = RiffFileHeaderReader.Read(source, "WAVE");
        var riffEnd = riff.EndOffset;
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);

        var hasFormat = false;
        var formatTag = (ushort)0;
        var channels = (ushort)0;
        var sampleRate = 0u;
        var byteRate = 0u;
        var blockAlign = (ushort)0;
        var bitsPerSample = (ushort)0;
        ulong dataSize = 0;
        long firstDataOffset = -1;
        var hasLegacyInfoListSize = false;
        var infoChunkIds = new List<string>();

        while (source.Position < riffEnd)
        {
            if (riffEnd - source.Position < 8)
            {
                throw new InvalidDataException("Incomplete WAVE chunk header.");
            }

            var chunkId = RiffFileHeaderReader.ReadFourCc(reader);
            var chunkSize = reader.ReadUInt32();
            var chunkBodyStart = source.Position;
            var chunkEnd = checked(source.Position + chunkSize);
            var paddedEnd = checked(chunkEnd + (chunkSize & 1));
            if (paddedEnd > riffEnd)
            {
                if (chunkId == "LIST" && riffEnd - chunkBodyStart >= 4)
                {
                    var listType = RiffFileHeaderReader.ReadFourCc(reader);
                    source.Position = chunkBodyStart;
                    if (listType == "INFO")
                    {
                        ReadInfoList(reader, source, riffEnd, infoChunkIds);
                        hasLegacyInfoListSize = true;
                        source.Position = riffEnd;
                        break;
                    }
                }

                throw new InvalidDataException($"WAVE chunk '{chunkId}' exceeds the RIFF boundary.");
            }

            if (chunkId == "fmt ")
            {
                if (chunkSize < 16)
                {
                    throw new InvalidDataException("WAVE fmt chunk is shorter than 16 bytes.");
                }

                formatTag = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                sampleRate = reader.ReadUInt32();
                byteRate = reader.ReadUInt32();
                blockAlign = reader.ReadUInt16();
                bitsPerSample = reader.ReadUInt16();
                hasFormat = true;
            }
            else if (chunkId == "data")
            {
                firstDataOffset = firstDataOffset < 0 ? source.Position : firstDataOffset;
                dataSize += chunkSize;
            }
            else if (chunkId == "LIST")
            {
                if (chunkSize < 4)
                {
                    throw new InvalidDataException("WAVE LIST chunk is shorter than its list type.");
                }

                ReadInfoList(reader, source, chunkEnd, infoChunkIds);
            }

            source.Position = paddedEnd;
        }

        if (source.Position != riffEnd || !hasFormat || firstDataOffset < 0)
        {
            throw new InvalidDataException("WAVE file is missing a valid fmt or data chunk.");
        }

        return new WaveFileHeader(
            formatTag,
            channels,
            sampleRate,
            byteRate,
            blockAlign,
            bitsPerSample,
            dataSize,
            firstDataOffset,
            riff.DeclaredSize,
            riff.SizeIncludesOuterHeader,
            hasLegacyInfoListSize,
            infoChunkIds.AsReadOnly());
    }

    private static void ReadInfoList(
        BinaryReader reader,
        Stream source,
        long listEnd,
        ICollection<string> chunkIds)
    {
        var listType = RiffFileHeaderReader.ReadFourCc(reader);
        if (listType != "INFO")
        {
            return;
        }

        while (source.Position < listEnd)
        {
            if (listEnd - source.Position < 8)
            {
                throw new InvalidDataException("Incomplete WAVE INFO metadata chunk.");
            }

            var chunkId = RiffFileHeaderReader.ReadFourCc(reader);
            var chunkSize = reader.ReadUInt32();
            var chunkEnd = checked(source.Position + chunkSize);
            var paddedEnd = checked(chunkEnd + (chunkSize & 1));
            if (paddedEnd > listEnd)
            {
                throw new InvalidDataException($"WAVE INFO chunk '{chunkId}' exceeds its LIST boundary.");
            }

            chunkIds.Add(chunkId);
            source.Position = paddedEnd;
        }
    }
}

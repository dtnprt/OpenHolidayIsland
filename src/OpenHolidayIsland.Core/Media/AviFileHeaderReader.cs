using System.Text;

namespace OpenHolidayIsland.Core.Media;

public sealed record AviChunkHeader(string Id, string? ListType, uint Size);

public sealed record AviFileHeader(
    uint RiffSize,
    IReadOnlyList<AviChunkHeader> Chunks);

public static class AviFileHeaderReader
{
    public static AviFileHeader Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanSeek)
        {
            throw new ArgumentException("AVI stream must be seekable.", nameof(source));
        }

        var riff = RiffFileHeaderReader.Read(source, "AVI ");
        var riffEnd = riff.EndOffset;
        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        var chunks = new List<AviChunkHeader>();

        while (source.Position < riffEnd)
        {
            if (riffEnd - source.Position < 8)
            {
                throw new InvalidDataException("Incomplete AVI chunk header.");
            }

            var chunkId = RiffFileHeaderReader.ReadFourCc(reader);
            var chunkSize = reader.ReadUInt32();
            var chunkEnd = checked(source.Position + chunkSize);
            var paddedEnd = checked(chunkEnd + (chunkSize & 1));
            if (paddedEnd > riffEnd)
            {
                throw new InvalidDataException($"AVI chunk '{chunkId}' exceeds the RIFF boundary.");
            }

            string? listType = null;
            if (chunkId == "LIST")
            {
                if (chunkSize < 4)
                {
                    throw new InvalidDataException("AVI LIST chunk is shorter than its list type.");
                }

                listType = RiffFileHeaderReader.ReadFourCc(reader);
            }

            chunks.Add(new AviChunkHeader(chunkId, listType, chunkSize));
            source.Position = paddedEnd;
        }

        if (source.Position != riffEnd ||
            !chunks.Any(chunk => chunk.Id == "LIST" && chunk.ListType == "hdrl") ||
            !chunks.Any(chunk => chunk.Id == "LIST" && chunk.ListType == "movi"))
        {
            throw new InvalidDataException("AVI file is missing its header or media list.");
        }

        return new AviFileHeader(riff.DeclaredSize, chunks.AsReadOnly());
    }
}

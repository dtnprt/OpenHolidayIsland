using System.Buffers.Binary;
using System.Text;

namespace OpenHolidayIsland.Core.Media;

public sealed record MidiFileHeader(
    ushort Format,
    ushort TrackCount,
    ushort Division,
    IReadOnlyList<uint> TrackSizes);

public static class MidiFileHeaderReader
{
    public static MidiFileHeader Read(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead || !source.CanSeek)
        {
            throw new ArgumentException("MIDI stream must be readable and seekable.", nameof(source));
        }

        using var reader = new BinaryReader(source, Encoding.ASCII, leaveOpen: true);
        if (RiffFileHeaderReader.ReadFourCc(reader) != "MThd")
        {
            throw new InvalidDataException("MIDI file is missing the MThd header.");
        }

        var headerLength = ReadUInt32BigEndian(reader);
        if (headerLength < 6 || (ulong)source.Position + headerLength > (ulong)source.Length)
        {
            throw new InvalidDataException("Invalid MIDI header length.");
        }

        var headerEnd = source.Position + headerLength;
        var format = ReadUInt16BigEndian(reader);
        var trackCount = ReadUInt16BigEndian(reader);
        var division = ReadUInt16BigEndian(reader);
        source.Position = headerEnd;

        var trackSizes = new List<uint>(trackCount);
        for (var index = 0; index < trackCount; index++)
        {
            if (source.Length - source.Position < 8 ||
                RiffFileHeaderReader.ReadFourCc(reader) != "MTrk")
            {
                throw new InvalidDataException($"MIDI track {index} is missing its MTrk header.");
            }

            var trackSize = ReadUInt32BigEndian(reader);
            var trackEnd = checked((ulong)source.Position + trackSize);
            if (trackEnd > (ulong)source.Length)
            {
                throw new InvalidDataException($"MIDI track {index} exceeds the end of the file.");
            }

            trackSizes.Add(trackSize);
            source.Position = (long)trackEnd;
        }

        return new MidiFileHeader(format, trackCount, division, trackSizes.AsReadOnly());
    }

    private static ushort ReadUInt16BigEndian(BinaryReader reader)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ushort)];
        reader.BaseStream.ReadExactly(bytes);
        return BinaryPrimitives.ReadUInt16BigEndian(bytes);
    }

    private static uint ReadUInt32BigEndian(BinaryReader reader)
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        reader.BaseStream.ReadExactly(bytes);
        return BinaryPrimitives.ReadUInt32BigEndian(bytes);
    }
}

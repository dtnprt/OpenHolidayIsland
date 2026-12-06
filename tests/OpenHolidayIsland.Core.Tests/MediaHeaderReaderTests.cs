using System.Buffers.Binary;
using System.Text;
using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.Core.Tests;

public sealed class MediaHeaderReaderTests
{
    [Fact]
    public void Bitmap_reader_parses_windows_dib_metadata()
    {
        using var stream = CreateBitmap();

        var header = BitmapHeaderReader.Read(stream);

        Assert.Equal(2, header.Width);
        Assert.Equal(1, header.Height);
        Assert.Equal((ushort)8, header.BitsPerPixel);
        Assert.Equal(0u, header.Compression);
        Assert.Equal(54u, header.PixelDataOffset);
    }

    [Fact]
    public void Bitmap_reader_keeps_truncated_payload_metadata_available()
    {
        using var stream = CreateBitmap(declaredFileSize: 100);

        var header = BitmapHeaderReader.Read(stream);

        Assert.True(header.HasTruncatedPayload);
        Assert.Equal(58, header.ActualFileSize);
    }

    [Fact]
    public void Wave_reader_parses_format_and_data_chunks()
    {
        using var stream = CreateWave();

        var header = WaveFileHeaderReader.Read(stream);

        Assert.Equal((ushort)1, header.FormatTag);
        Assert.Equal((ushort)2, header.ChannelCount);
        Assert.Equal(44_100u, header.SampleRate);
        Assert.Equal(4ul, header.DataSize);
        Assert.Equal(44L, header.FirstDataOffset);
    }

    [Theory]
    [InlineData(uint.MaxValue)]
    [InlineData(0x80808080u)]
    public void Wave_reader_handles_info_lists_with_invalid_legacy_chunk_length(uint listSize)
    {
        using var stream = CreateWaveWithTrailingInfoList(listSize);

        var header = WaveFileHeaderReader.Read(stream);

        Assert.True(header.HasLegacyInfoListSize);
        Assert.Contains("ICRD", header.InfoChunkIds);
    }

    [Fact]
    public void Wave_reader_accepts_legacy_riff_size_that_includes_outer_header()
    {
        using var stream = CreateWave();
        stream.Position = 4;
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(48u);
        }

        stream.Position = 0;
        var header = WaveFileHeaderReader.Read(stream);

        Assert.True(header.RiffSizeIncludesOuterHeader);
    }

    [Fact]
    public void Midi_reader_parses_track_directory_without_decoding_events()
    {
        using var stream = CreateMidi();

        var header = MidiFileHeaderReader.Read(stream);

        Assert.Equal((ushort)0, header.Format);
        Assert.Equal((ushort)1, header.TrackCount);
        Assert.Equal((ushort)480, header.Division);
        Assert.Equal(new uint[] { 4 }, header.TrackSizes);
    }

    [Fact]
    public void Avi_reader_validates_required_lists_and_riff_boundaries()
    {
        using var stream = CreateAvi();

        var header = AviFileHeaderReader.Read(stream);

        Assert.Equal(28u, header.RiffSize);
        Assert.Contains(header.Chunks, chunk => chunk.ListType == "hdrl");
        Assert.Contains(header.Chunks, chunk => chunk.ListType == "movi");
    }

    private static MemoryStream CreateBitmap(uint declaredFileSize = 58)
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("BM"));
            writer.Write(declaredFileSize);
            writer.Write(0u);
            writer.Write(54u);
            writer.Write(40u);
            writer.Write(2);
            writer.Write(1);
            writer.Write((ushort)1);
            writer.Write((ushort)8);
            writer.Write(0u);
            writer.Write(4u);
            writer.Write(0);
            writer.Write(0);
            writer.Write(0u);
            writer.Write(0u);
            writer.Write(new byte[4]);
        }

        stream.Position = 0;
        return stream;
    }

    private static MemoryStream CreateWaveWithTrailingInfoList(uint listSize)
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(64u);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16u);
            writer.Write((ushort)1);
            writer.Write((ushort)1);
            writer.Write(22_050u);
            writer.Write(22_050u);
            writer.Write((ushort)1);
            writer.Write((ushort)8);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(4u);
            writer.Write(new byte[4]);
            writer.Write(Encoding.ASCII.GetBytes("LIST"));
            writer.Write(listSize);
            writer.Write(Encoding.ASCII.GetBytes("INFO"));
            writer.Write(Encoding.ASCII.GetBytes("ICRD"));
            writer.Write(4u);
            writer.Write(Encoding.ASCII.GetBytes("1996"));
        }

        stream.Position = 0;
        return stream;
    }

    private static MemoryStream CreateWave()
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(40u);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(16u);
            writer.Write((ushort)1);
            writer.Write((ushort)2);
            writer.Write(44_100u);
            writer.Write(176_400u);
            writer.Write((ushort)4);
            writer.Write((ushort)16);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(4u);
            writer.Write(new byte[4]);
        }

        stream.Position = 0;
        return stream;
    }

    private static MemoryStream CreateMidi()
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("MThd"));
            WriteBigEndian(writer, 6u);
            WriteBigEndian(writer, (ushort)0);
            WriteBigEndian(writer, (ushort)1);
            WriteBigEndian(writer, (ushort)480);
            writer.Write(Encoding.ASCII.GetBytes("MTrk"));
            WriteBigEndian(writer, 4u);
            writer.Write(new byte[] { 0, 0xff, 0x2f, 0 });
        }

        stream.Position = 0;
        return stream;
    }

    private static MemoryStream CreateAvi()
    {
        var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(28u);
            writer.Write(Encoding.ASCII.GetBytes("AVI "));
            WriteList(writer, "hdrl");
            WriteList(writer, "movi");
        }

        stream.Position = 0;
        return stream;
    }

    private static void WriteList(BinaryWriter writer, string type)
    {
        writer.Write(Encoding.ASCII.GetBytes("LIST"));
        writer.Write(4u);
        writer.Write(Encoding.ASCII.GetBytes(type));
    }

    private static void WriteBigEndian(BinaryWriter writer, ushort value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(ushort)];
        BinaryPrimitives.WriteUInt16BigEndian(bytes, value);
        writer.Write(bytes);
    }

    private static void WriteBigEndian(BinaryWriter writer, uint value)
    {
        Span<byte> bytes = stackalloc byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(bytes, value);
        writer.Write(bytes);
    }
}

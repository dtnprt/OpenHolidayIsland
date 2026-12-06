using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyDataReaderTests
{
    [Fact]
    public void Numeric_table_reader_parses_values_and_keeps_annotations_and_footer_lines()
    {
        const string input =
            "  2  2  1  15  5  0  0  1  0  100 kleiner Zeltplatz\r\n" +
            "Bau- |Bau- |Kapa-\r\n" +
            "  0  0  0  0  0  -1  0  0  0  100 Brücke\r\n";

        var document = LegacyNumericTableReader.Read(new StringReader(input), valueCount: 10);

        Assert.Equal(2, document.Rows.Count);
        Assert.Equal(10, document.Rows[0].Values.Count);
        Assert.Equal(2, document.Rows[0].Values[0]);
        Assert.Equal("kleiner Zeltplatz", document.Rows[0].Annotation);
        Assert.Equal(-1, document.Rows[1].Values[5]);
        Assert.Equal("Brücke", document.Rows[1].Annotation);
        Assert.Single(document.NonDataLines);
        Assert.Equal(2, document.NonDataLines[0].LineNumber);
    }

    [Fact]
    public void Numeric_table_reader_rejects_malformed_numeric_records()
    {
        var exception = Assert.Throws<FormatException>(
            () => LegacyNumericTableReader.Read(new StringReader("1 nope label"), valueCount: 2));

        Assert.Contains("line 1", exception.Message);
    }

    [Fact]
    public void Numeric_table_reader_handles_two_column_ground_records()
    {
        var document = LegacyNumericTableReader.Read(
            new StringReader("2 0 {Sand}\r\n2 2\r\n"),
            valueCount: 2);

        Assert.Equal(2, document.Rows.Count);
        Assert.Equal("{Sand}", document.Rows[0].Annotation);
        Assert.Equal(new[] { 2, 2 }, document.Rows[1].Values);
    }

    [Fact]
    public void Numeric_table_reader_can_decode_windows_1252()
    {
        var bytes = LegacyTextEncodings.Windows1252.GetBytes("1 Hütte");
        using var stream = new MemoryStream(bytes);

        var document = LegacyNumericTableReader.Read(
            stream,
            LegacyTextEncodings.Windows1252,
            valueCount: 1);

        Assert.Equal("Hütte", document.Rows[0].Annotation);
    }

    [Fact]
    public void Map_header_reader_reads_length_prefixed_version_and_leaves_payload_available()
    {
        var bytes = new byte[] { 5, (byte)'1', (byte)'.', (byte)'0', (byte)'0', (byte)'0', 0, 0x1c, 0 };
        using var stream = new MemoryStream(bytes);

        var header = LegacyMapVersionPrefix.Read(stream);

        Assert.Equal("1.000", header.Version);
        Assert.Equal(7, stream.Position);
        Assert.Equal(0x1c, stream.ReadByte());
    }

    [Fact]
    public void Map_header_reader_rejects_truncated_or_overlong_versions()
    {
        using var truncated = new MemoryStream([5, (byte)'1']);
        using var overlong = new MemoryStream([7, (byte)'1', (byte)'.', (byte)'1', (byte)'0', (byte)'0', (byte)'0', (byte)'0']);

        Assert.Throws<EndOfStreamException>(() => LegacyMapVersionPrefix.Read(truncated));
        Assert.Throws<InvalidDataException>(() => LegacyMapVersionPrefix.Read(overlong));
    }

    [Fact]
    public void Map_header_reader_ignores_the_unused_byte_of_the_version_field()
    {
        // a save of Hurry Up has 01 in the sixth byte of the string[6]
        using var stream = new MemoryStream([5, (byte)'1', (byte)'.', (byte)'1', (byte)'0', (byte)'0', 1, 0x1b]);

        Assert.Equal("1.100", LegacyMapVersionPrefix.Read(stream).Version);
        Assert.Equal(0x1b, stream.ReadByte());
    }
}

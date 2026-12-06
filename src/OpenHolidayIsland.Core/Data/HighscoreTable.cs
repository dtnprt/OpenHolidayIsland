using System.Buffers.Binary;
using System.Text;

namespace OpenHolidayIsland.Core.Data;

/// <summary>One line of the high score table (a record of 67 bytes).</summary>
public sealed record HighscoreEntry(string Name, string Date, int Points, string Money)
{
    public static HighscoreEntry Empty { get; } = new(string.Empty, string.Empty, 0, string.Empty);

    public bool IsEmpty => Points == 0 && Name.Length == 0 && Date.Length == 0 && Money.Length == 0;
}

/// <summary>
/// The table of <c>HIGHSCOR.WAV</c> (the base game) and <c>HIGHSCO2.WAV</c> (the expansion), not a sound in spite of the
/// name: 10 places for each of 7 goals, stored place by place (<c>place * 469 + goal * 67</c>, 1040:1853). A record is
/// the name and the date as Pascal strings of 20 characters (21 bytes each), the points as 32-bit integer (+0x2A) and the
/// money as a Pascal string (+0x2E). The shipped files only hold empty places whose unused bytes are filled with
/// rubbish, so strings are read by their length byte alone. Goal 0 is the standard game, 1 to 6 are the scenarios.
/// </summary>
public sealed class HighscoreTable
{
    public const int Places = 10;
    public const int Goals = 7;
    public const int RecordSize = 0x43;
    public const int RowSize = Goals * RecordSize;
    public const int FileSize = Places * RowSize;
    private const int TextSize = 21;
    private const int DateOffset = 0x15;
    private const int PointsOffset = 0x2A;
    private const int MoneyOffset = 0x2E;

    private readonly HighscoreEntry[,] _entries = new HighscoreEntry[Goals, Places];

    public HighscoreTable()
    {
        for (var goal = 0; goal < Goals; goal++)
        {
            for (var place = 0; place < Places; place++)
            {
                _entries[goal, place] = HighscoreEntry.Empty;
            }
        }
    }

    public HighscoreEntry this[int goal, int place] => _entries[goal, place];

    public static HighscoreTable Parse(ReadOnlySpan<byte> data)
    {
        var table = new HighscoreTable();
        if (data.Length < FileSize)
        {
            return table;
        }

        var encoding = LegacyTextEncodings.Windows1252;
        for (var goal = 0; goal < Goals; goal++)
        {
            for (var place = 0; place < Places; place++)
            {
                var record = data.Slice((place * RowSize) + (goal * RecordSize), RecordSize);
                table._entries[goal, place] = new HighscoreEntry(
                    ReadString(record, 0, encoding),
                    ReadString(record, DateOffset, encoding),
                    BinaryPrimitives.ReadInt32LittleEndian(record[PointsOffset..]),
                    ReadString(record, MoneyOffset, encoding));
            }
        }

        return table;
    }

    public byte[] ToBytes()
    {
        var data = new byte[FileSize];
        var encoding = LegacyTextEncodings.Windows1252;
        for (var goal = 0; goal < Goals; goal++)
        {
            for (var place = 0; place < Places; place++)
            {
                var record = data.AsSpan((place * RowSize) + (goal * RecordSize), RecordSize);
                var entry = _entries[goal, place];
                WriteString(record, 0, entry.Name, encoding);
                WriteString(record, DateOffset, entry.Date, encoding);
                BinaryPrimitives.WriteInt32LittleEndian(record[PointsOffset..], entry.Points);
                WriteString(record, MoneyOffset, entry.Money, encoding);
            }
        }

        return data;
    }

    /// <summary>
    /// 1040:1BDF: the new entry takes the last place of the goal, then the goal is sorted by points, the older
    /// entry first on a draw (1040:1853, a bubble sort that swaps only on "less than"). Returns the place, or -1 if
    /// the entry did not make it into the table. Not original: the original overwrites the last place even with
    /// fewer points; here an entry that does not beat the last place is dropped.
    /// </summary>
    public int Add(int goal, HighscoreEntry entry)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(goal);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(goal, Goals);
        var list = Enumerable.Range(0, Places).Select(p => _entries[goal, p]).ToList();
        if (entry.Points <= list[Places - 1].Points)
        {
            return -1;
        }

        list[Places - 1] = entry;
        for (var pass = 0; pass < Places - 1; pass++)
        {
            for (var i = 0; i < Places - 1; i++)
            {
                if (list[i].Points < list[i + 1].Points)
                {
                    (list[i], list[i + 1]) = (list[i + 1], list[i]);
                }
            }
        }

        for (var place = 0; place < Places; place++)
        {
            _entries[goal, place] = list[place];
        }

        return list.IndexOf(entry);
    }

    /// <summary>1040:1CA7: empties all places of one goal.</summary>
    public void Clear(int goal)
    {
        for (var place = 0; place < Places; place++)
        {
            _entries[goal, place] = HighscoreEntry.Empty;
        }
    }

    public static HighscoreTable Load(string file)
    {
        try
        {
            return File.Exists(file) ? Parse(File.ReadAllBytes(file)) : new HighscoreTable();
        }
        catch (IOException)
        {
            return new HighscoreTable();
        }
        catch (UnauthorizedAccessException)
        {
            return new HighscoreTable();
        }
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
        var temporary = file + ".tmp";
        File.WriteAllBytes(temporary, ToBytes());
        File.Move(temporary, file, overwrite: true);
    }

    private static string ReadString(ReadOnlySpan<byte> record, int offset, Encoding encoding)
    {
        var length = Math.Min((int)record[offset], TextSize - 1);
        return encoding.GetString(record.Slice(offset + 1, length));
    }

    private static void WriteString(Span<byte> record, int offset, string text, Encoding encoding)
    {
        var bytes = encoding.GetBytes(text);
        var length = Math.Min(bytes.Length, TextSize - 1);
        record[offset] = (byte)length;
        bytes.AsSpan(0, length).CopyTo(record[(offset + 1)..]);
    }
}

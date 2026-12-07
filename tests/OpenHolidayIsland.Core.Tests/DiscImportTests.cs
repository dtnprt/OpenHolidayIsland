using System.Text;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class DiscImportTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public DiscImportTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [Fact]
    public void A_disc_image_is_set_up_in_the_folder_of_its_kind_without_the_setup()
    {
        var image = Path.Combine(_folder, "disc.iso");
        WriteIso(image, new Dictionary<string, string>
        {
            ["DATA/HAUSDATA.DAT"] = "1 2 3",
            ["GRAFIK/TVBILD.BMP"] = "bild",
            ["TEXTE/SONSTIGE.TXT"] = "_TXTLaden_\r\nLaden",
            ["SZENARIO/GELD.HIS"] = new string('x', 5000), // over two sectors
            ["UPGRADE/SONSTIGE.TXT"] = "neu",
            ["SETUP.EXE"] = "setup",
            ["VFW1.1E/READ.ME"] = "vfw",
        });

        var data = Path.Combine(_folder, "data");
        var reports = new List<double>();
        var folder = DiscImport.Import(image, data, new Collect(reports));

        Assert.Equal(Path.Combine(data, "cd-ext"), folder);
        Assert.Equal(new string('x', 5000), File.ReadAllText(Path.Combine(folder, "SZENARIO", "GELD.HIS")));
        Assert.Equal("neu", File.ReadAllText(Path.Combine(folder, "UPGRADE", "SONSTIGE.TXT")));
        Assert.False(File.Exists(Path.Combine(folder, "SETUP.EXE")));
        Assert.False(Directory.Exists(Path.Combine(folder, "VFW1.1E")));
        Assert.False(Directory.Exists(folder + ".import"));
        Assert.Equal(1, reports[^1], 3);

        // again: the folder is replaced
        Assert.Equal(folder, DiscImport.Import(image, data));
    }

    [Fact]
    public void Kinds_of_disc_and_cue_sheets_are_recognised()
    {
        Assert.Equal(DiscKind.German, DiscImport.Recognise(["DATA/A.DAT", "SPRADEU1/X.WAV"]));
        Assert.Equal(DiscKind.GermanExtended, DiscImport.Recognise(["DATA/A.DAT", "UPGRADE/B.HIS"]));
        Assert.Equal(DiscKind.English, DiscImport.Recognise(["DATA/A.DAT", "UPGRADE/B.HIS", "SPRACHE1/X.WAV"]));
        Assert.Equal("cd-en", DiscImport.FolderName(DiscKind.English));

        var cue = Path.Combine(_folder, "disc.cue");
        File.WriteAllText(cue, "FILE \"disc (Track 1).bin\" BINARY\r\n  TRACK 01 MODE1/2352\r\nFILE \"disc (Track 2).bin\" BINARY\r\n");
        Assert.Equal(Path.Combine(_folder, "disc (Track 1).bin"), DiscImport.DataImage(cue));
    }

    [Fact]
    public void Audio_tracks_of_a_cue_sheet_become_wav_files()
    {
        var image = Path.Combine(_folder, "disc.iso");
        WriteIso(image, new Dictionary<string, string>
        {
            ["DATA/HAUSDATA.DAT"] = "1",
            ["GRAFIK/TVBILD.BMP"] = "bild",
            ["TEXTE/SONSTIGE.TXT"] = "Laden",
            ["SZENARIO/GELD.HIS"] = "x",
        });

        // track 2: two sectors of pause, then three sectors of samples 0, 1, 2, ...
        var audio = new byte[5 * 2352];
        for (var i = 2 * 2352; i < audio.Length; i += 2)
        {
            BitConverter.TryWriteBytes(audio.AsSpan(i), (short)((i - (2 * 2352)) / 2));
        }

        File.WriteAllBytes(Path.Combine(_folder, "disc (Track 2).bin"), audio);
        var cue = Path.Combine(_folder, "disc.cue");
        File.WriteAllText(cue, "FILE \"disc.iso\" BINARY\r\n  TRACK 01 MODE1/2048\r\n    INDEX 01 00:00:00\r\n" +
            "FILE \"disc (Track 2).bin\" BINARY\r\n  TRACK 02 AUDIO\r\n    INDEX 00 00:00:00\r\n    INDEX 01 00:00:02\r\n");

        var tracks = DiscImport.ReadCue(cue);
        Assert.Equal([false, true], tracks.Select(t => t.Audio));
        Assert.Equal(2 * 2352, tracks[1].Start);

        var folder = DiscImport.Import(cue, Path.Combine(_folder, "data"));
        using var wav = File.OpenRead(Path.Combine(folder, DiscImport.AudioFolder, DiscImport.AudioTrackName(2)));
        var pcm = OpenHolidayIsland.Core.Media.PcmAudio.ReadWave(wav);
        Assert.Equal((44100, 2), (pcm.SampleRate, pcm.Channels));
        Assert.Equal(3 * 2352 / 2, pcm.Samples.Length);
        Assert.Equal([0, 1, 2, 3], pcm.Samples.Take(4).Select(v => (int)v));
    }

    [Fact]
    public void Tracks_in_one_file_end_where_the_next_one_begins()
    {
        var cue = Path.Combine(_folder, "one.cue");
        File.WriteAllText(cue, "FILE \"one.bin\" BINARY\n  TRACK 01 MODE1/2352\n    INDEX 01 00:00:00\n" +
            "  TRACK 02 AUDIO\n    INDEX 00 01:00:00\n    INDEX 01 01:02:00\n  TRACK 03 AUDIO\n    INDEX 01 02:00:00\n");
        var tracks = DiscImport.ReadCue(cue);
        Assert.Equal(60L * 75 * 2352, tracks[0].End);
        Assert.Equal(62L * 75 * 2352, tracks[1].Start);
        Assert.Equal(120L * 75 * 2352, tracks[1].End);
        Assert.Null(tracks[2].End);
    }

    [Fact]
    public void An_image_without_the_game_is_refused()
    {
        var image = Path.Combine(_folder, "other.iso");
        WriteIso(image, new Dictionary<string, string> { ["README.TXT"] = "nichts" });
        Assert.Throws<InvalidDataException>(() => DiscImport.Import(image, Path.Combine(_folder, "data")));
        Assert.False(Directory.Exists(Path.Combine(_folder, "data", "cd")));
    }

    private sealed class Collect(List<double> into) : IProgress<double>
    {
        public void Report(double value) => into.Add(value);
    }

    // A minimal ISO 9660 image: volume descriptor in sector 16, then one sector per directory and the files.
    private static void WriteIso(string path, Dictionary<string, string> files)
    {
        const int sector = 2048;
        var directories = files.Keys.Select(k => k.Contains('/') ? k[..k.IndexOf('/')] : string.Empty).Distinct().Where(d => d.Length > 0).ToList();
        var next = 18L; // 16 descriptor, 17 root
        var directorySectors = directories.ToDictionary(d => d, _ => next++);
        var fileSectors = new Dictionary<string, (long First, byte[] Bytes)>();
        foreach (var (name, text) in files)
        {
            var bytes = Encoding.ASCII.GetBytes(text);
            fileSectors[name] = (next, bytes);
            next += Math.Max(1, (bytes.Length + sector - 1) / sector);
        }

        var image = new byte[next * sector];
        image[16 * sector] = 1;
        Encoding.ASCII.GetBytes("CD001").CopyTo(image, (16 * sector) + 1);
        Record(image, (16 * sector) + 156, "\0", 17, sector, true);

        var root = new List<(string Name, long First, long Length, bool Directory)>();
        root.AddRange(directories.Select(d => (d, directorySectors[d], (long)sector, true)));
        root.AddRange(files.Where(f => !f.Key.Contains('/')).Select(f => (f.Key + ";1", fileSectors[f.Key].First, (long)fileSectors[f.Key].Bytes.Length, false)));
        Directory(image, 17, 17, root);
        foreach (var directory in directories)
        {
            Directory(image, directorySectors[directory], 17, [.. files.Keys.Where(k => k.StartsWith(directory + "/", StringComparison.Ordinal))
                .Select(k => (k[(directory.Length + 1)..] + ";1", fileSectors[k].First, (long)fileSectors[k].Bytes.Length, false))]);
        }

        foreach (var (first, bytes) in fileSectors.Values)
        {
            bytes.CopyTo(image, first * sector);
        }

        File.WriteAllBytes(path, image);

        static void Directory(byte[] image, long at, long parent, List<(string Name, long First, long Length, bool Directory)> entries)
        {
            var offset = (int)(at * sector);
            offset += Record(image, offset, "\0", at, sector, true);
            offset += Record(image, offset, "\u0001", parent, sector, true);
            foreach (var (name, first, length, directory) in entries)
            {
                offset += Record(image, offset, name, first, length, directory);
            }
        }

        static int Record(byte[] image, int offset, string name, long first, long length, bool directory)
        {
            var size = 33 + name.Length + ((33 + name.Length) % 2);
            image[offset] = (byte)size;
            BitConverter.GetBytes((uint)first).CopyTo(image, offset + 2);
            BitConverter.GetBytes((uint)length).CopyTo(image, offset + 10);
            image[offset + 25] = (byte)(directory ? 2 : 0);
            image[offset + 32] = (byte)name.Length;
            Encoding.Latin1.GetBytes(name).CopyTo(image, offset + 33);
            return size;
        }
    }
}

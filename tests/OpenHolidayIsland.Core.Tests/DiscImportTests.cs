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

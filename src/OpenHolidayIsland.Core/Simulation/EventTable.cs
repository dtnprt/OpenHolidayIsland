using System.Globalization;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

public enum EventKind
{
    Contest = 0,
    Auction = 1,
    Catastrophe = 2,
    Bankruptcy = 3,
    Congratulation = 4,
    PlayerSells = 5,
    NewBuilding = 6,

    /// <summary>News of a sabotage; no row of the event files has this kind.</summary>
    Sabotage = 7,
}

/// <summary>
/// One row of <c>EREIGNIS.DAT</c>: fixed 10-character columns "Wahrscheinlichkeit, VonWann, BisWann,
/// WieLangSchon, Dauer, Mindestkosten, Nachricht davor, Nachricht, Nachricht danach, WasPassiert, Typ,
/// Wer", followed by a name. Times are days since the start of the game. The message numbers are groups
/// of three variants in NACHRICH.TXT and index FILENAME.DAT (picture) and FILMNAME.DAT (film).
/// </summary>
public sealed record EventDefinition(
    int Probability,
    int From,
    int To,
    int Duration,
    long MinimumCost,
    int MessageBefore,
    int Message,
    int MessageAfter,
    int Subject,
    EventKind Kind,
    string Name)
{
    private const int Columns = 12;
    private const int ColumnWidth = 10;

    public static IReadOnlyList<EventDefinition> Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var result = new List<EventDefinition>();
        var values = new long[Columns];
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length < Columns * ColumnWidth)
            {
                continue;
            }

            var numeric = true;
            for (var i = 0; i < Columns && numeric; i++)
            {
                numeric = long.TryParse(line.AsSpan(i * ColumnWidth, ColumnWidth), NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]);
            }

            if (numeric)
            {
                result.Add(new EventDefinition(
                    (int)values[0], (int)values[1], (int)values[2], (int)values[4], values[5],
                    (int)values[6], (int)values[7], (int)values[8], (int)values[9], (EventKind)values[10],
                    line[(Columns * ColumnWidth)..].Trim()));
            }
        }

        return result;
    }

    /// <summary>The event list of a scenario; EREIGNIS.DAT for everything else.</summary>
    public static string FileFor(string scenarioPath) => ScenarioDefinition.Find(scenarioPath)?.EventFile ?? "EREIGNIS.DAT";

    public static IReadOnlyList<EventDefinition> Load(GameDataInstallation installation, string scenarioPath = "")
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (!installation.TryOpenDataFile(FileFor(scenarioPath), out var stream) || stream is null)
        {
            return [];
        }

        using (stream)
        using (var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252))
        {
            return Read(reader);
        }
    }
}

using System.Globalization;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>
/// One row of <c>COMPBAU.DAT</c>: what the computer players may build for one need. Columns: HAUSDATA star
/// category, two building kinds and four types; -1 stands for "any" (matching 10a8:03A6).
/// </summary>
public sealed record OpponentChoice(int Stars, int KindA, int KindB, int TypeA, int TypeB, int TypeC, int TypeD)
{
    public bool Allows(BuildingInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        return (Stars == -1 || info.Stars == Stars)
            && (KindA == -1 || info.Kind == KindA || KindB == -1 || info.Kind == KindB)
            && (TypeA == -1 || info.Type == TypeA || TypeB == -1 || info.Type == TypeB ||
                TypeC == -1 || info.Type == TypeC || TypeD == -1 || info.Type == TypeD);
    }
}

/// <summary>The build table of the computer players; rows are indexed by <see cref="OpponentNeed"/>.</summary>
public static class OpponentRules
{
    private const int Columns = 7;

    /// <summary>The table of the shipped <c>COMPBAU.DAT</c>, used when the file is missing.</summary>
    public static IReadOnlyList<OpponentChoice> Default { get; } =
    [
        new(-1, 9, 10, -1, -1, -1, -1),
        new(-1, -1, -1, 32, 32, 32, 32),
        new(-1, -1, -1, 33, 33, 33, 33),
        new(-1, -1, -1, 28, 28, 28, 28),
        new(-1, 6, 6, -1, -1, -1, -1),
        new(-1, 5, 5, -1, -1, -1, -1),
        new(-1, 3, 3, -1, -1, -1, -1),
        new(-1, 4, 4, -1, -1, -1, -1),
        new(-1, 2, 2, -1, -1, -1, -1),
        new(-1, 8, 8, -1, -1, -1, -1),
        new(-1, 0, 1, -1, -1, -1, -1),
    ];

    public static IReadOnlyList<OpponentChoice> Read(TextReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var rows = new List<OpponentChoice>();
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            var v = new List<int>();
            foreach (var token in line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
                {
                    break;
                }

                v.Add(number);
            }

            if (v.Count >= Columns)
            {
                rows.Add(new OpponentChoice(v[0], v[1], v[2], v[3], v[4], v[5], v[6]));
            }
        }

        return rows;
    }

    public static IReadOnlyList<OpponentChoice> Load(GameDataInstallation installation)
    {
        ArgumentNullException.ThrowIfNull(installation);
        if (!installation.TryOpenDataFile("COMPBAU.DAT", out var stream) || stream is null)
        {
            return Default;
        }

        using var reader = new StreamReader(stream, LegacyTextEncodings.Windows1252);
        var rows = Read(reader);
        return rows.Count >= Default.Count ? rows : Default;
    }
}

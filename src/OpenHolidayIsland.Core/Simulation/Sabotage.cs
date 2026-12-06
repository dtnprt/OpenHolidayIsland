using System.Globalization;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Simulation;

/// <summary>The kinds of sabotage in the order of <c>TEXTE/SABOTAGE.TXT</c>.</summary>
public enum SabotageKind
{
    Piranhas,
    Bomb,
    StinkBomb,
    Shark,
    Rats,
    SoftSoap,
    Delay,
    Slander,
    Road,
}

/// <summary>One entry of the sabotage catalogue; the price is in DM.</summary>
public sealed record SabotageEntry(string Name, string Picture, string Description, string Target, long Cost, IReadOnlyList<int> Types)
{
    private const int Block = 6;
    private const int Unused = 255;

    /// <summary>
    /// Two headings, then blocks of six lines: name, picture, description, target, price in currency units and
    /// the building types or categories it applies to.
    /// </summary>
    public static IReadOnlyList<SabotageEntry> Read(IReadOnlyList<string>? lines, int currencyFactor)
    {
        var result = new List<SabotageEntry>();
        for (var i = 2; lines is not null && i + Block <= lines.Count; i += Block)
        {
            if (!long.TryParse(lines[i + 4].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var cost))
            {
                break;
            }

            var types = lines[i + 5].Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => int.TryParse(t, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : Unused)
                .Where(v => v != Unused)
                .ToList();
            result.Add(new SabotageEntry(
                lines[i].Trim(),
                Path.GetFileNameWithoutExtension(lines[i + 1].Trim()),
                lines[i + 2].Trim(),
                lines[i + 3].Trim(),
                cost * currencyFactor,
                types));
        }

        return result;
    }

    public static IReadOnlyList<SabotageEntry> Load(GameDataInstallation installation, int currencyFactor)
    {
        ArgumentNullException.ThrowIfNull(installation);
        return Read(installation.ReadTextLines("SABOTAGE.TXT"), currencyFactor);
    }
}

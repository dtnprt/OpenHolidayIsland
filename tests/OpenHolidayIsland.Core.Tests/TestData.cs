namespace OpenHolidayIsland.Core.Tests;

/// <summary>Finds a local original installation for the tests that need one (they pass without it).</summary>
internal static class TestData
{
    /// <summary>The disc folder <paramref name="disc"/> ("cd" or "cd-ext") in or below <paramref name="directory"/>, else the plain path.</summary>
    public static string Disc(string directory, string disc)
    {
        var inPrivate = Path.Combine(directory, "private", "data", disc);
        return Directory.Exists(inPrivate) ? inPrivate : Path.Combine(directory, "data", disc);
    }
}

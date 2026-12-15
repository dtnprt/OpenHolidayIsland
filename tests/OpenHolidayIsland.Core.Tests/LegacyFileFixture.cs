using System.Buffers.Binary;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

/// <summary>A zeroed file with the original's layout: lists of the given length, no original data.</summary>
internal static class LegacyFileFixture
{
    public static byte[] Create(int owners, int lodging = 0)
    {
        // Longer than any layout, so that the fixed offsets can be filled before the length is known.
        var bytes = new byte[0xd0000];
        BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(LegacyScenarioState.ListOffset + 2), (ushort)lodging);

        // Behind the four counts and the records stand DS:133C, DS:1478 and DS:1479.
        var parameters = LegacyScenarioState.ListOffset + 8 + (lodging * LegacyFileLayout.LodgingSize);
        bytes[parameters + 2] = (byte)owners;

        return bytes[..LegacyFileLayout.TryReadPrefix(bytes)!.Length];
    }
}

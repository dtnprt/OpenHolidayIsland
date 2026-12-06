namespace OpenHolidayIsland.Core.World;

public sealed class LegacyMapGrid
{
    public const int StorageSideLength = 0xfb;
    public const int StorageCellCount = StorageSideLength * StorageSideLength;
    public const int FirstPlayableCoordinate = 1;
    public const int LastPlayableCoordinate = 0xf9;

    private readonly byte[] _storage;

    public LegacyMapGrid(byte initialValue = 0)
    {
        _storage = new byte[StorageCellCount];
        if (initialValue != 0)
        {
            Array.Fill(_storage, initialValue);
        }
    }

    public LegacyMapGrid(ReadOnlySpan<byte> storage)
    {
        if (storage.Length != StorageCellCount)
        {
            throw new ArgumentException(
                $"Grid storage must contain exactly {StorageCellCount} bytes.",
                nameof(storage));
        }

        _storage = storage.ToArray();
    }

    public ReadOnlyMemory<byte> Storage => _storage;

    /// <summary>Replaces the whole storage (used when restoring a saved game).</summary>
    public void CopyFrom(ReadOnlySpan<byte> storage)
    {
        if (storage.Length != StorageCellCount)
        {
            throw new ArgumentException($"Grid storage must contain exactly {StorageCellCount} bytes.", nameof(storage));
        }

        storage.CopyTo(_storage);
    }

    public byte GetValue(int row, int column)
    {
        ValidateCoordinate(row, nameof(row));
        ValidateCoordinate(column, nameof(column));
        return _storage[(row * StorageSideLength) + column];
    }

    public void SetValue(int row, int column, byte value)
    {
        ValidateCoordinate(row, nameof(row));
        ValidateCoordinate(column, nameof(column));
        _storage[(row * StorageSideLength) + column] = value;
    }

    private static void ValidateCoordinate(int coordinate, string parameterName)
    {
        if (coordinate < FirstPlayableCoordinate || coordinate > LastPlayableCoordinate)
        {
            throw new ArgumentOutOfRangeException(
                parameterName,
                coordinate,
                $"Playable coordinates range from {FirstPlayableCoordinate} to {LastPlayableCoordinate}.");
        }
    }
}

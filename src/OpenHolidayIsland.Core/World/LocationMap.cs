namespace OpenHolidayIsland.Core.World;

/// <summary>
/// The "Lagequalität" map of the original: 126x126 bytes at half the map resolution
/// (index <c>(row/2)*126 + col/2</c>), stored in .HIS/.MAP files right after the nine grids. 127 is the
/// neutral value of the open sea. Buildings change it around themselves (<c>1030:1AE9</c>).
/// </summary>
public sealed class LocationMap
{
    public const int Side = 126;
    public const int Size = Side * Side;
    public const byte Neutral = 127;

    /// <summary>Largest radius of a building's influence in half cells (MODATYP "_MaxLageeinfluss_" 30 / 2).</summary>
    public const int MaxRadius = 15;

    private readonly byte[] _values;

    public LocationMap()
    {
        _values = new byte[Size];
        Array.Fill(_values, Neutral);
    }

    public LocationMap(ReadOnlySpan<byte> values)
    {
        if (values.Length != Size)
        {
            throw new ArgumentException($"A location map has {Size} bytes.", nameof(values));
        }

        _values = values.ToArray();
    }

    public ReadOnlyMemory<byte> Values => _values;

    /// <summary>Value for a map cell (row, col in 0..250), 0 outside.</summary>
    public byte At(int row, int col) =>
        row is < 0 or > 250 || col is < 0 or > 250 ? (byte)0 : _values[((row / 2) * Side) + (col / 2)];

    public void Set(int row, int col, byte value) => _values[((row / 2) * Side) + (col / 2)] = value;

    public void CopyFrom(ReadOnlySpan<byte> values)
    {
        if (values.Length != Size)
        {
            throw new ArgumentException($"A location map has {Size} bytes.", nameof(values));
        }

        values.CopyTo(_values);
    }

    /// <summary>
    /// Applies the influence of a building centred at (row, col). <paramref name="effect"/> is the HAUSDATA
    /// column "Veränderung der Lagequalität" in percent (100 = none). It fades linearly with the Manhattan
    /// distance; removing a building applies the reciprocal factor. <paramref name="radius"/> (in half cells)
    /// overrides the reach derived from the effect (sabotage, contests, oil).
    /// </summary>
    public void Influence(int row, int col, int effect, bool remove = false, int? radius = null)
    {
        if (effect == 100)
        {
            return;
        }

        var reach = radius ?? Math.Max(1, Math.Min(MaxRadius, Math.Abs(effect - 100) / 6));
        int centreRow = row / 2, centreCol = col / 2;
        for (var i = Math.Max(0, centreRow - reach); i <= Math.Min(Side - 1, centreRow + reach); i++)
        {
            for (var j = Math.Max(0, centreCol - reach); j <= Math.Min(Side - 1, centreCol + reach); j++)
            {
                var distance = Math.Abs(centreCol - j) + Math.Abs(centreRow - i);
                var weight = Math.Max(0, reach + 1 - distance);
                var factor = (((effect - 100) * weight) / (reach + 1)) + 100;
                if (remove)
                {
                    factor = (10000 + (factor / 2)) / factor;
                }

                var index = (i * Side) + j;
                _values[index] = (byte)Math.Max(2, Math.Min(255, ((_values[index] * factor) + 50) / 100));
            }
        }
    }
}

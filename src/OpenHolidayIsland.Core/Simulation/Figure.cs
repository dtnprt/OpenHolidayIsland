namespace OpenHolidayIsland.Core.Simulation;

/// <summary>Kinds of moving figures; the numbers are those of the original's sprite records.</summary>
public static class FigureKind
{
    public const int Whale = 2;
    public const int Shark = 3;
    public const int Car1 = 0x11;
    public const int Car6 = 0x16;
    public const int PlaneA = 7;
    public const int PlaneB = 8;
    public const int PlaneC = 9;
    public const int ShadowA = 10;
    public const int Explosion = 0x19;
    public const int Rubble = 0x25;
    public const int Worker = 0x26;
    public const int Helicopter = 0x2e;
    public const int HelicopterShadow = 0x2f;
    public const int Ship1 = 0x22;
    public const int Ship2 = 0x23;
    public const int Ship3 = 0x24;
    public const int BoatBlue = 0x20;
    public const int BoatRed = 0x21;
    public const int OilSlick1 = 0x2b;
    public const int OilSlick2 = 0x2c;
    public const int OilSlick3 = 0x2d;
}

/// <summary>A figure on the map: stands on a cell and shows one picture of ANIMDAT1.</summary>
public sealed class Figure
{
    public int Kind { get; init; }

    public int Row { get; set; }

    public int Col { get; set; }

    /// <summary>Pixel offset of the picture from the cell.</summary>
    public int OffsetX { get; set; }

    public int OffsetY { get; set; }

    /// <summary>Row of ANIMDAT1.DAT.</summary>
    public int Frame { get; set; }

    /// <summary>Counts up with every tick of the animation.</summary>
    public int Age { get; set; }

    /// <summary>The figure is taken away when <see cref="Age"/> reaches this; 0 = stays until removed.</summary>
    public int Life { get; set; }

    /// <summary>Own state of cars and ships (not touched by the ageing of the figures).</summary>
    public int Phase { get; set; }

    public int Step { get; set; }

    /// <summary>The offset is a point on a path: the picture is centred on it (boats).</summary>
    public bool Centered { get; init; }

    /// <summary>Height above the ground in pixels (planes).</summary>
    public int Altitude { get; set; }

    /// <summary>Position in cells with fractions (planes move smoothly over cells).</summary>
    public double X { get; set; }

    public double Y { get; set; }

    /// <summary>Direction 0..7 of a boat or ship.</summary>
    public int Direction { get; set; }

    /// <summary>Goal cell of a boat.</summary>
    public int GoalRow { get; set; }

    public int GoalCol { get; set; }

    /// <summary>Home cell (planes: the end of the runway; ships: the map corner they came from).</summary>
    public int HomeRow { get; set; }

    public int HomeCol { get; set; }

    /// <summary>Flight level of planes and the helicopter (field +0x26 of the original record).</summary>
    public int Level { get; set; }

    /// <summary>Ticks to wait (helicopter on the pad, ship in the harbour).</summary>
    public int Wait { get; set; }

    /// <summary>Helicopter: legs of its polygon still to fly, cells flown on this leg, cells per leg.</summary>
    public int Legs { get; set; }

    public int LegCells { get; set; }

    public int LegLength { get; set; }

    /// <summary>The shadow that runs with a plane or helicopter.</summary>
    public Figure? Partner { get; set; }

    /// <summary>Owner of the cause (sabotage, event): lets the cause remove its figures again.</summary>
    public int Tag { get; init; }
}

using System.Buffers.Binary;
using OpenHolidayIsland.Core.Data;

namespace OpenHolidayIsland.Core.Tests;

public sealed class LegacyScenarioStateTests
{
    private const int AccountBlock = 0x19b;

    // No islands, one house of type 18 at (10, 20), one other building of type 51 at (30, 40).
    private static byte[] File(byte typeInGrid = 18, int padding = 0)
    {
        var file = new byte[LegacyScenarioState.ListOffset + 8 + 0x2c + 0x1b + padding + LegacyScenarioState.AccountsFromEnd];
        var types = LegacyScenarioReader.RuntimeGridOffset + (2 * 251 * 251);
        file[types + (10 * 251) + 20] = typeInGrid;
        file[types + (30 * 251) + 40] = 51;

        var p = LegacyScenarioState.ListOffset + 2;
        p = Record(file, p, 1, 0x2c, 18, 55, 80, 10, 20, 126, 0x12, 440);
        Record(file, p, 1, 0x1b, 51, 40, 100, 30, 40, 127, 0x16, 7200);

        var accounts = file.AsSpan(file.Length - LegacyScenarioState.AccountsFromEnd);
        accounts[AccountBlock + 1] = 7;
        accounts[AccountBlock + 0x30] = 59;
        BinaryPrimitives.WriteInt32LittleEndian(accounts[(AccountBlock + 0x90 + 4)..], 91_800);
        BinaryPrimitives.WriteInt32LittleEndian(accounts[(AccountBlock + 0xb0 + 4)..], 50_000);
        return file;
    }

    private static int Record(byte[] file, int at, int count, int size, byte type, byte stars, byte connection, int row, int col, byte condition, int chargeOffset, int charge)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(at), (ushort)count);
        var record = file.AsSpan(at + 2, size);
        record[0] = type;
        record[1] = stars;
        record[2] = connection;
        BinaryPrimitives.WriteUInt16LittleEndian(record[3..], (ushort)row);
        BinaryPrimitives.WriteUInt16LittleEndian(record[5..], (ushort)col);
        record[7] = condition;
        BinaryPrimitives.WriteInt32LittleEndian(record[chargeOffset..], charge);
        return at + 2 + size;
    }

    [Fact]
    public void Buildings_and_owners_are_read_at_the_original_offsets()
    {
        var state = LegacyScenarioState.TryRead(File())!;

        Assert.Equal(new LegacyBuildingState(18, 55, 80, 10, 20, 126, 440), state.Buildings[0]);
        Assert.Equal(new LegacyBuildingState(51, 40, 100, 30, 40, 127, 7200), state.Buildings[1]);
        Assert.Equal(59, state.OwnerStates[0].Reputation);
        Assert.Equal(new LegacyOwnerState(7, 0, 91_800, 50_000), state.OwnerStates[1]);
    }

    [Fact]
    public void Files_whose_records_do_not_match_the_map_are_ignored()
    {
        Assert.Null(LegacyScenarioState.TryRead(File(typeInGrid: 19)));
        Assert.Null(LegacyScenarioState.TryRead(new byte[100]));
    }

    [Fact]
    public void Insurance_and_start_day_are_read_at_the_original_offsets()
    {
        var file = File();
        file[LegacyScenarioState.ListOffset - 1] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(file.Length - LegacyScenarioState.DayCounterFromEnd), 107);

        var state = LegacyScenarioState.TryRead(file)!;

        Assert.True(state.Insured);
        Assert.Equal(107, state.StartDay); // 16 April 1996, as in the scenario "Luxus"

        // a saved game counts on: 393 is 27 January 1997 (saved in the original)
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(file.Length - LegacyScenarioState.DayCounterFromEnd), 393);
        Assert.Equal(393, LegacyScenarioState.TryRead(file)!.StartDay);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(file.Length - LegacyScenarioState.DayCounterFromEnd), 30_000);
        Assert.Null(LegacyScenarioState.TryRead(file)!.StartDay);
    }

    [Fact]
    public void The_saved_view_is_read_from_the_block_in_front_of_the_lists()
    {
        var file = File();
        Assert.Null(LegacyScenarioState.TryRead(file)!.ViewOrigin);

        // KOENIG.HIS: DS:5530/5532 = 204/180, the hotel row the original shows at the start
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(0x9ed43), 204);
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(0x9ed45), 180);
        Assert.Equal((204, 180), LegacyScenarioState.TryRead(file)!.ViewOrigin);

        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(0x9ed43), 300);
        Assert.Null(LegacyScenarioState.TryRead(file)!.ViewOrigin);
    }

    [Fact]
    public void Scenario_number_difficulty_and_credit_limit_are_read_for_saved_games()
    {
        var file = File(padding: 2000);
        file[0x9fad1] = 3; // DS:006E, Monopolus
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(0x9fabc), 1); // DS:008C, medium
        var limit = LegacyScenarioState.ListOffset + 8 + 0x2c + 0x1b + 25; // behind the empty list of sites
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(limit), 4_000_000);
        var state = LegacyScenarioState.TryRead(file)!;
        Assert.Equal(3, state.ScenarioNumber);
        Assert.Equal(1, state.DifficultyLevel);
        Assert.Equal(4_000_000, state.MaxDebt);
        Assert.Null(state.Opponents);

        file[limit - 24] = 7; // DS:1478 and the number of players behind it
        file[limit - 23] = 8;
        Assert.Equal(7, LegacyScenarioState.TryRead(file)!.Opponents);

        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(0x9fabc), 7);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(limit), 0);
        state = LegacyScenarioState.TryRead(file)!;
        Assert.Null(state.DifficultyLevel);
        Assert.Null(state.MaxDebt);
    }

    [Fact]
    public void The_month_step_and_the_sums_of_the_month_follow_the_list_of_sites()
    {
        var file = File(padding: 2000);
        var lodging = LegacyScenarioState.ListOffset + 2 + 2;
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(lodging + 0x10), 12);
        var step = LegacyScenarioState.ListOffset + 8 + 0x2c + 0x1b + 827; // behind the empty list of sites
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(step), 0x1f);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(step + 0x68 + (5 * 0x20)), 165_100); // hotel upkeep, player

        var state = LegacyScenarioState.TryRead(file)!;

        Assert.Equal(0x1f, state.MonthStep);
        Assert.Equal(165_100, state.MonthStatistics![5][0]);
        Assert.Equal(12, state.Buildings[0].Staying);
        Assert.Equal(0, state.Buildings[1].Staying);
    }

    [Fact]
    public void A_business_brings_its_guests_and_utilisation_of_the_month()
    {
        var file = File(padding: 2000);
        var business = LegacyScenarioState.ListOffset + 2 + 2 + 0x2c + 2;
        BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(business + 0x0c), 301); // more than it holds
        file[business + 0x15] = 75;

        var state = LegacyScenarioState.TryRead(file)!;

        Assert.Equal(301, state.Buildings[1].Staying);
        Assert.Equal(75, state.Buildings[1].Occupancy);
        Assert.Equal(0, state.Buildings[0].Occupancy);
    }

    [Fact]
    public void An_implausible_day_counter_is_ignored()
    {
        var state = LegacyScenarioState.TryRead(File())!;

        Assert.Null(state.StartDay);
        Assert.False(state.Insured);
    }
}

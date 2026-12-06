using OpenHolidayIsland.Core.Media;
using OpenHolidayIsland.Core.Simulation;

namespace OpenHolidayIsland.Core.Tests;

public sealed class EventTests
{
    [Fact]
    public void Event_rows_use_fixed_columns_of_ten_characters()
    {
        const string text =
            "   1000000       401       420         0         0         0        67         0         0        17         6         0         Neueshaus\r\n" +
            "     Warhrsch.   VonWann  BisWann\r\n" +
            "      1000       435       505         0        30     80000         9        10        11         0         1         0        AuktionStonehenge\r\n";

        var events = EventDefinition.Read(new StringReader(text));

        Assert.Equal(2, events.Count);
        Assert.Equal((401, 420, 67, 17, EventKind.NewBuilding), (events[0].From, events[0].To, events[0].MessageBefore, events[0].Subject, events[0].Kind));
        Assert.Equal((30, 80000L, 9, 10, 11), (events[1].Duration, events[1].MinimumCost, events[1].MessageBefore, events[1].Message, events[1].MessageAfter));
    }

    [Theory]
    [InlineData("SZENARIO/GELD.HIS", "EREIGN1.DAT")]
    [InlineData("CD\\SZENARIO\\Oeko.his", "EREIGN6.DAT")]
    [InlineData("MAPS/TUTORIAL.MAP", "EREIGNIS.DAT")]
    public void Every_scenario_has_its_own_event_list(string scenario, string file) =>
        Assert.Equal(file, EventDefinition.FileFor(scenario));

    [Fact]
    public void Cinepak_vector_frame_paints_a_block_from_its_codebook()
    {
        byte[] frame =
        [
            0, 0, 0, 37, 0, 4, 0, 4, 0, 1,           // frame header: 4x4, one strip
            0x10, 0, 0, 27, 0, 0, 0, 0, 0, 4, 0, 4,  // strip header
            0x22, 0, 0, 10, 10, 20, 30, 40, 0, 0,    // V1 codebook: one colour entry
            0x32, 0, 0, 5, 0,                        // all blocks V1, index 0
        ];
        var decoder = new CinepakDecoder(4, 4);

        decoder.Decode(frame);

        Assert.Equal(10, decoder.Frame.Pixels[0]);
        Assert.Equal(20, decoder.Frame.Pixels[(0 * 16) + (2 * 4)]);
        Assert.Equal(30, decoder.Frame.Pixels[(2 * 16) + (0 * 4)]);
        Assert.Equal(40, decoder.Frame.Pixels[(3 * 16) + (3 * 4)]);
    }

    [Fact]
    public void Ms_adpcm_block_starts_with_its_two_stored_samples()
    {
        byte[] block = [0, 16, 0, 200, 0, 100, 0, 0x00];

        var samples = MsAdpcm.Decode(block, 1, block.Length);

        // sample2, sample1, then two nibbles predicted with coefficients 256/0.
        Assert.Equal([100, 200, 200, 200], samples.Select(s => (int)s));
    }
}

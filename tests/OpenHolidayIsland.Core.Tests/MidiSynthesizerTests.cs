using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.Core.Tests;

public sealed class MidiSynthesizerTests
{
    // Format 0, 96 ticks per quarter, tempo 500 000 us: one quarter note A4, then (running status) its release.
    private static readonly byte[] OneNote =
    [
        (byte)'M', (byte)'T', (byte)'h', (byte)'d', 0, 0, 0, 6, 0, 0, 0, 1, 0, 96,
        (byte)'M', (byte)'T', (byte)'r', (byte)'k', 0, 0, 0, 18,
        0x00, 0xff, 0x51, 0x03, 0x07, 0xa1, 0x20,
        0x00, 0x90, 69, 100,
        0x60, 69, 0,
        0x00, 0xff, 0x2f, 0x00,
    ];

    [Fact]
    public void Notes_get_times_from_the_tempo_and_running_status()
    {
        var note = Assert.Single(MidiSynthesizer.ReadNotes(new MemoryStream(OneNote)));

        Assert.Equal(69, note.Key);
        Assert.Equal(0, note.Start, 3);
        Assert.Equal(0.5, note.Duration, 3);
    }

    [Fact]
    public void Render_produces_audible_samples()
    {
        var pcm = MidiSynthesizer.Render(new MemoryStream(OneNote), 8000);

        Assert.Equal(1, pcm.Channels);
        Assert.InRange(pcm.Samples.Length, 7000, 9000);
        Assert.Contains(pcm.Samples, s => Math.Abs((int)s) > 20000);
    }

    [Fact]
    public void Eight_bit_wave_becomes_signed_sixteen_bit()
    {
        byte[] wave =
        [
            (byte)'R', (byte)'I', (byte)'F', (byte)'F', 38, 0, 0, 0, (byte)'W', (byte)'A', (byte)'V', (byte)'E',
            (byte)'f', (byte)'m', (byte)'t', (byte)' ', 16, 0, 0, 0, 1, 0, 1, 0, 0x22, 0x56, 0, 0, 0x22, 0x56, 0, 0, 1, 0, 8, 0,
            (byte)'d', (byte)'a', (byte)'t', (byte)'a', 2, 0, 0, 0, 128, 255,
        ];

        var pcm = PcmAudio.ReadWave(new MemoryStream(wave));

        Assert.Equal(22050, pcm.SampleRate);
        Assert.Equal([0, 127 << 8], pcm.Samples.Select(s => (int)s));
    }
}

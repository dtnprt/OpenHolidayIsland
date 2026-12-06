using OpenHolidayIsland.Core.Media;

namespace OpenHolidayIsland.Core.Tests;

public sealed class AudioMixerTests
{
    private sealed class Constant(float value) : IMusicStream
    {
        public bool Ended { get; set; }

        public void Read(Span<float> stereo) => stereo.Fill(value);
    }

    [Fact]
    public void Computed_music_follows_the_music_volume_and_gives_way_to_stored_music()
    {
        var mixer = new AudioMixer(1000);
        mixer.PlayStream(new Constant(100));
        mixer.SetGains(1, 2);
        Assert.All(Read(mixer, 3), s => Assert.Equal(200, s));

        mixer.PlayMusic(null);
        Assert.All(Read(mixer, 3), s => Assert.Equal(0, s));
    }

    [Fact]
    public void A_sound_font_setting_picks_a_bank_or_the_own_synthesizer()
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "b.SF2"), []);
            File.WriteAllBytes(Path.Combine(folder, "a.sf2"), []);
            File.WriteAllBytes(Path.Combine(folder, "c.txt"), []);
            var found = SoundFonts.Find([folder, Path.Combine(folder, "missing")]);

            Assert.Equal(["a.sf2", "b.SF2"], found.Select(Path.GetFileName));
            Assert.Equal(found[0], SoundFonts.Resolve(SoundFonts.Automatic, found));
            Assert.Equal(found[1], SoundFonts.Resolve(found[1], found));
            Assert.Equal(found[0], SoundFonts.Resolve("/gone.sf2", found));
            Assert.Null(SoundFonts.Resolve(SoundFonts.BuiltIn, found));
            Assert.Null(SoundFonts.Resolve(SoundFonts.Automatic, []));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static PcmAudio Mono(int rate, params short[] samples) => new(samples, rate, 1);

    private static short[] Read(AudioMixer mixer, int frames)
    {
        var output = new short[frames * AudioMixer.OutputChannels];
        mixer.Read(output);
        return output;
    }

    [Fact]
    public void Silence_without_sources()
    {
        var output = new short[] { 7, 7, 7, 7 };

        new AudioMixer().Read(output);

        Assert.Equal(new short[4], output);
    }

    [Fact]
    public void Mono_effect_is_resampled_to_both_channels_and_ends()
    {
        var mixer = new AudioMixer(2000);
        mixer.PlayEffect(Mono(1000, 100, 300));

        Assert.Equal(new short[] { 100, 100, 200, 200, 300, 300, 300, 300, 0, 0 }, Read(mixer, 5));
    }

    [Fact]
    public void Stereo_channels_stay_apart()
    {
        var mixer = new AudioMixer(1000);
        mixer.PlayEffect(new PcmAudio([1, 2, 3, 4], 1000, 2));

        Assert.Equal(new short[] { 1, 2, 3, 4 }, Read(mixer, 2));
    }

    [Fact]
    public void Music_loops_and_stops()
    {
        var mixer = new AudioMixer(1000);
        mixer.PlayMusic(Mono(1000, 5, 6));

        Assert.Equal(new short[] { 5, 5, 6, 6, 5, 5 }, Read(mixer, 3));
        mixer.PlayMusic(null);
        Assert.Equal(new short[2], Read(mixer, 1));
    }

    [Fact]
    public void The_tune_of_the_end_plays_once()
    {
        var mixer = new AudioMixer(1000);
        mixer.PlayMusic(Mono(1000, 5, 6), loop: false);

        Assert.Equal(new short[] { 5, 5, 6, 6, 0, 0, 0, 0 }, Read(mixer, 4));
        Assert.False(mixer.MusicPlaying);

        var stream = new Constant(1);
        mixer.PlayStream(stream);
        Assert.True(mixer.MusicPlaying);
        stream.Ended = true;
        Assert.False(mixer.MusicPlaying);
    }

    [Fact]
    public void Film_sound_is_reported_until_it_ends()
    {
        var mixer = new AudioMixer(1000);
        mixer.PlayMovie(Mono(1000, 1, 1));

        Assert.True(mixer.MoviePlaying);
        Read(mixer, 2);
        Assert.False(mixer.MoviePlaying);
    }

    [Fact]
    public void Gains_apply_per_group_and_the_sum_is_clipped()
    {
        var mixer = new AudioMixer(1000);
        mixer.SetGains(sound: 2, music: 0.5f);
        mixer.PlayEffect(Mono(1000, 1000, 30000));
        mixer.PlayMusic(Mono(1000, 200));

        Assert.Equal(new short[] { 2100, 2100, short.MaxValue, short.MaxValue }, Read(mixer, 2));
    }

    [Fact]
    public void A_seventh_effect_replaces_the_oldest()
    {
        var mixer = new AudioMixer(1000);
        for (var i = 0; i <= AudioMixer.EffectVoices; i++)
        {
            mixer.PlayEffect(Mono(1000, (short)(1 << i)));
        }

        Assert.Equal((short)((1 << (AudioMixer.EffectVoices + 1)) - 2), Read(mixer, 1)[0]);
    }
}

using System.Buffers.Binary;

namespace OpenHolidayIsland.Core.Media;

public readonly record struct MidiNote(double Start, double Duration, int Channel, int Program, int Key, double Level);

/// <summary>
/// A deliberately small software synthesizer for the original MIDI music (neither SDL nor a plain
/// Linux system can play MIDI files). It uses one wavetable per General MIDI instrument family and noise
/// bursts for the drum channel; it is not meant to sound like a 1996 sound card.
/// </summary>
public static class MidiSynthesizer
{
    private const int DrumChannel = 9;
    private const int TableSize = 2048;
    private const double MaxSeconds = 600;

    private enum Family
    {
        Piano,
        Mallet,
        Organ,
        Guitar,
        Bass,
        Strings,
        Brass,
        Reed,
        Lead,
        Pad,
    }

    // Harmonic amplitudes per family.
    private static readonly double[][] Harmonics =
    [
        [1, 0.4, 0.2, 0.1, 0.05],
        [1, 0, 0.35, 0, 0.1],
        [1, 0.6, 0, 0.35, 0, 0, 0, 0.2],
        [1, 0.5, 0.3, 0.15, 0.1, 0.05],
        [1, 0.45, 0.15, 0.08],
        [1, 0.5, 0.33, 0.2, 0.15, 0.1],
        [1, 0.7, 0.5, 0.35, 0.25, 0.15],
        [1, 0.1, 0.45, 0.05, 0.2],
        [1, 0, 0.33, 0, 0.2, 0, 0.14],
        [1, 0.3, 0.1],
    ];

    private static readonly float[][] Tables = Harmonics.Select(BuildTable).ToArray();

    public static PcmAudio Render(Stream source, int sampleRate = 22050)
    {
        var notes = ReadNotes(source);
        var length = notes.Count == 0 ? 0 : Math.Min(MaxSeconds, notes.Max(n => n.Start + n.Duration) + 0.5);
        var mix = new float[(int)(length * sampleRate)];
        var random = new Random(1996);
        foreach (var note in notes)
        {
            if (note.Channel == DrumChannel)
            {
                Drum(mix, sampleRate, note, random);
            }
            else
            {
                Tone(mix, sampleRate, note);
            }
        }

        var peak = 0f;
        foreach (var v in mix)
        {
            peak = Math.Max(peak, Math.Abs(v));
        }

        var gain = peak > 0 ? 28000f / peak : 0;
        var samples = new short[mix.Length];
        for (var i = 0; i < mix.Length; i++)
        {
            samples[i] = (short)(mix[i] * gain);
        }

        return new PcmAudio(samples, sampleRate, 1);
    }

    /// <summary>All notes of a standard MIDI file with times in seconds (tempo changes applied).</summary>
    public static IReadOnlyList<MidiNote> ReadNotes(Stream source)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var buffer = new MemoryStream();
        source.CopyTo(buffer);
        var data = buffer.ToArray();
        buffer.Position = 0;
        var header = MidiFileHeaderReader.Read(buffer);
        if ((header.Division & 0x8000) != 0)
        {
            throw new InvalidDataException("SMPTE time division is not supported.");
        }

        var events = new List<(long Tick, int Order, byte Status, int A, int B)>();
        var offset = 8 + (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(4));
        foreach (var size in header.TrackSizes)
        {
            offset += 8;
            ReadTrack(data.AsSpan(offset, (int)size), events);
            offset += (int)size;
        }

        events.Sort((x, y) => x.Tick != y.Tick ? x.Tick.CompareTo(y.Tick) : x.Order.CompareTo(y.Order));

        var notes = new List<MidiNote>();
        var open = new Dictionary<(int Channel, int Key), (double Start, int Program, double Level)>();
        var program = new int[16];
        var volume = Enumerable.Repeat(100, 16).ToArray();
        var expression = Enumerable.Repeat(127, 16).ToArray();
        double time = 0, secondsPerTick = 0.5 / Math.Max(1, (int)header.Division);
        long tick = 0;
        foreach (var e in events)
        {
            time += (e.Tick - tick) * secondsPerTick;
            tick = e.Tick;
            if (e.Status == 0xff)
            {
                secondsPerTick = e.A / 1_000_000.0 / Math.Max(1, (int)header.Division);
                continue;
            }

            var channel = e.Status & 0x0f;
            switch (e.Status & 0xf0)
            {
                case 0x90 when e.B > 0:
                    Release(channel, e.A);
                    open[(channel, e.A)] = (time, program[channel], e.B / 127.0 * volume[channel] / 127.0 * expression[channel] / 127.0);
                    break;
                case 0x80:
                case 0x90:
                    Release(channel, e.A);
                    break;
                case 0xb0 when e.A == 7:
                    volume[channel] = e.B;
                    break;
                case 0xb0 when e.A == 11:
                    expression[channel] = e.B;
                    break;
                case 0xc0:
                    program[channel] = e.A;
                    break;
            }
        }

        foreach (var key in open.Keys.ToList())
        {
            Release(key.Channel, key.Key);
        }

        return notes;

        void Release(int channel, int key)
        {
            if (open.Remove((channel, key), out var n))
            {
                notes.Add(new MidiNote(n.Start, Math.Max(0.02, time - n.Start), channel, n.Program, key, n.Level));
            }
        }
    }

    private static void ReadTrack(ReadOnlySpan<byte> track, List<(long, int, byte, int, int)> events)
    {
        var position = 0;
        long tick = 0;
        byte running = 0;
        while (position < track.Length)
        {
            tick += Variable(track, ref position);
            if (position >= track.Length)
            {
                return;
            }

            var status = track[position];
            if (status >= 0x80)
            {
                position++;
            }
            else if (running >= 0x80)
            {
                status = running;
            }
            else
            {
                throw new InvalidDataException("MIDI data byte without running status.");
            }

            if (status == 0xff)
            {
                var type = track[position++];
                var length = (int)Variable(track, ref position);
                if (type == 0x51 && length == 3)
                {
                    events.Add((tick, events.Count, 0xff, (track[position] << 16) | (track[position + 1] << 8) | track[position + 2], 0));
                }

                if (type == 0x2f)
                {
                    return;
                }

                position += length;
            }
            else if (status is 0xf0 or 0xf7)
            {
                var length = (int)Variable(track, ref position);
                position += length;
            }
            else
            {
                running = status;
                var oneByte = (status & 0xf0) is 0xc0 or 0xd0;
                if (position + (oneByte ? 1 : 2) > track.Length)
                {
                    return;
                }

                int a = track[position++];
                int b = oneByte ? 0 : track[position++];
                events.Add((tick, events.Count, status, a, b));
            }
        }
    }

    private static long Variable(ReadOnlySpan<byte> data, ref int position)
    {
        long value = 0;
        for (var i = 0; i < 4 && position < data.Length; i++)
        {
            var b = data[position++];
            value = (value << 7) | (uint)(b & 0x7f);
            if (b < 0x80)
            {
                break;
            }
        }

        return value;
    }

    private static float[] BuildTable(double[] harmonics)
    {
        var table = new float[TableSize];
        var total = harmonics.Sum();
        for (var i = 0; i < TableSize; i++)
        {
            double v = 0;
            for (var h = 0; h < harmonics.Length; h++)
            {
                v += harmonics[h] * Math.Sin(2 * Math.PI * (h + 1) * i / TableSize);
            }

            table[i] = (float)(v / total);
        }

        return table;
    }

    private static Family FamilyOf(int program) => program switch
    {
        < 8 => Family.Piano,
        < 16 => Family.Mallet,
        < 24 => Family.Organ,
        < 32 => Family.Guitar,
        < 40 => Family.Bass,
        < 56 => Family.Strings,
        < 64 => Family.Brass,
        < 80 => Family.Reed,
        < 88 => Family.Lead,
        < 104 => Family.Pad,
        < 112 => Family.Guitar,
        _ => Family.Mallet,
    };

    private static void Tone(float[] mix, int rate, MidiNote note)
    {
        var family = FamilyOf(note.Program);
        var (attack, decay, sustain, release, gain) = family switch
        {
            Family.Piano => (0.004, 0.9, 0.0, 0.12, 1.0),
            Family.Mallet => (0.002, 0.35, 0.0, 0.1, 0.9),
            Family.Organ => (0.01, 1.0, 0.85, 0.05, 0.6),
            Family.Guitar => (0.003, 0.6, 0.0, 0.08, 0.9),
            Family.Bass => (0.006, 0.8, 0.3, 0.06, 1.2),
            Family.Strings => (0.08, 1.0, 0.8, 0.2, 0.55),
            Family.Brass => (0.03, 0.5, 0.7, 0.08, 0.6),
            Family.Reed => (0.03, 0.8, 0.75, 0.08, 0.65),
            Family.Lead => (0.01, 0.6, 0.6, 0.08, 0.5),
            _ => (0.15, 1.5, 0.7, 0.4, 0.45),
        };
        var table = Tables[(int)family];
        var frequency = 440 * Math.Pow(2, (note.Key - 69) / 12.0);
        var step = frequency * TableSize / rate;
        var start = (int)(note.Start * rate);
        var held = (int)(note.Duration * rate);
        var total = Math.Min(mix.Length - start, held + (int)(release * rate));
        var attackSamples = Math.Max(1, (int)(attack * rate));
        var decayFactor = Math.Exp(-3.0 / (decay * rate));
        var releaseSamples = Math.Max(1, (int)(release * rate));
        double phase = 0, fall = 1;
        var level = (float)(note.Level * gain);
        for (var i = 0; i < total; i++)
        {
            double envelope;
            if (i < attackSamples)
            {
                envelope = (double)i / attackSamples;
            }
            else
            {
                fall *= decayFactor;
                envelope = sustain + ((1 - sustain) * fall);
            }

            if (i > held)
            {
                envelope *= Math.Max(0, 1 - ((double)(i - held) / releaseSamples));
            }

            mix[start + i] += table[(int)phase & (TableSize - 1)] * (float)envelope * level;
            phase += step;
        }
    }

    private static void Drum(float[] mix, int rate, MidiNote note, Random random)
    {
        // kick, snare/clap, toms, hats and cymbals
        var (length, tone, noise, gain) = note.Key switch
        {
            35 or 36 => (0.18, 60.0, 0.05, 1.4),
            38 or 39 or 40 => (0.14, 190.0, 0.9, 0.8),
            41 or 43 or 45 or 47 or 48 or 50 => (0.2, 80.0 + ((note.Key - 41) * 14), 0.1, 0.9),
            42 or 44 => (0.04, 0.0, 1.0, 0.35),
            46 => (0.18, 0.0, 1.0, 0.35),
            49 or 51 or 52 or 55 or 57 or 59 => (0.5, 0.0, 1.0, 0.25),
            >= 60 and <= 64 => (0.12, 220.0 + ((note.Key - 60) * 30), 0.08, 0.7),
            _ => (0.06, 700.0, 0.5, 0.35),
        };
        var start = (int)(note.Start * rate);
        var total = Math.Min(mix.Length - start, (int)(length * rate));
        var previous = 0.0;
        for (var i = 0; i < total; i++)
        {
            var envelope = Math.Exp(-4.0 * i / total);
            var white = (random.NextDouble() * 2) - 1;
            var hiss = tone == 0 ? white - previous : white;
            previous = white;
            var body = tone > 0 ? Math.Sin(2 * Math.PI * tone * i / rate) : 0;
            mix[start + i] += (float)(((body * (1 - noise)) + (hiss * noise)) * envelope * note.Level * gain);
        }
    }
}

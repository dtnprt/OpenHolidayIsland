namespace OpenHolidayIsland.Core.Media;

/// <summary>
/// Software mixer for effect voices, one looping music track (stored or computed while it plays) and one film sound track. The output is
/// interleaved 16 bit stereo; <see cref="Read"/> may be called from an audio thread.
/// </summary>
public sealed class AudioMixer
{
    public const int OutputChannels = 2;
    public const int EffectVoices = 6;

    private readonly Lock _lock = new();
    private readonly Voice[] _effects = new Voice[EffectVoices];
    private Voice _music;
    private Voice _movie;
    private int _next;
    private IMusicStream? _stream;
    private float[] _streamed = [];
    private float _soundGain = 1;
    private float _musicGain = 1;

    public AudioMixer(int sampleRate = 44100)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        SampleRate = sampleRate;
    }

    public int SampleRate { get; }

    /// <summary>Music is sounding (false once a tune that does not loop has ended, or without music).</summary>
    public bool MusicPlaying
    {
        get
        {
            lock (_lock)
            {
                return _music.Audio is not null || _stream is { Ended: false };
            }
        }
    }

    public bool MoviePlaying
    {
        get
        {
            lock (_lock)
            {
                return _movie.Audio is not null;
            }
        }
    }

    /// <summary>Linear gain of a volume slider position 0..1.</summary>
    public static float Gain(double volume) => volume <= 0.001 ? 0 : (float)(volume * 1.5);

    public void SetGains(float sound, float music)
    {
        lock (_lock)
        {
            _soundGain = sound;
            _musicGain = music;
        }
    }

    /// <summary>Plays an effect; if all voices are busy the oldest one is replaced.</summary>
    public void PlayEffect(PcmAudio audio)
    {
        ArgumentNullException.ThrowIfNull(audio);
        lock (_lock)
        {
            _effects[_next] = new Voice(audio, false);
            _next = (_next + 1) % EffectVoices;
        }
    }

    /// <summary>Starts music, looping unless <paramref name="loop"/> is false; null stops it.</summary>
    public void PlayMusic(PcmAudio? audio, bool loop = true)
    {
        lock (_lock)
        {
            _music = new Voice(audio, loop);
            _stream = null;
        }
    }

    /// <summary>Starts music that is computed while it plays.</summary>
    public void PlayStream(IMusicStream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        lock (_lock)
        {
            _music = default;
            _stream = stream;
        }
    }

    /// <summary>Starts the sound track of a film; null stops it.</summary>
    public void PlayMovie(PcmAudio? audio)
    {
        lock (_lock)
        {
            _movie = new Voice(audio, false);
        }
    }

    /// <summary>Fills the buffer with the next stereo frames.</summary>
    public void Read(Span<short> output)
    {
        lock (_lock)
        {
            if (_stream is not null)
            {
                if (_streamed.Length < output.Length)
                {
                    _streamed = new float[output.Length];
                }

                _stream.Read(_streamed.AsSpan(0, output.Length));
            }

            for (var i = 0; i + 1 < output.Length; i += OutputChannels)
            {
                float left = 0, right = 0;
                for (var v = 0; v < _effects.Length; v++)
                {
                    _effects[v].Mix(SampleRate, _soundGain, ref left, ref right);
                }

                _movie.Mix(SampleRate, _soundGain, ref left, ref right);
                _music.Mix(SampleRate, _musicGain, ref left, ref right);
                if (_stream is not null)
                {
                    left += _musicGain * _streamed[i];
                    right += _musicGain * _streamed[i + 1];
                }
                output[i] = (short)Math.Clamp(left, short.MinValue, short.MaxValue);
                output[i + 1] = (short)Math.Clamp(right, short.MinValue, short.MaxValue);
            }
        }
    }

    private struct Voice(PcmAudio? audio, bool loop)
    {
        private double _position;

        public PcmAudio? Audio { get; private set; } = audio is { Samples.Length: > 0 } ? audio : null;

        /// <summary>Adds one output frame (linear interpolation to the output rate) and advances.</summary>
        public void Mix(int outputRate, float gain, ref float left, ref float right)
        {
            if (Audio is not { } source)
            {
                return;
            }

            var frames = source.Samples.Length / source.Channels;
            var index = (int)_position;
            if (index >= frames)
            {
                Audio = null;
                return;
            }

            var next = index + 1 < frames ? index + 1 : loop ? 0 : index;
            var part = (float)(_position - index);
            var second = source.Channels - 1;
            left += gain * Lerp(source.Samples[index * source.Channels], source.Samples[next * source.Channels], part);
            right += gain * Lerp(
                source.Samples[(index * source.Channels) + second], source.Samples[(next * source.Channels) + second], part);

            _position += (double)source.SampleRate / outputRate;
            if (_position >= frames)
            {
                if (loop)
                {
                    _position %= frames;
                }
                else
                {
                    Audio = null;
                }
            }
        }

        private static float Lerp(float a, float b, float part) => a + ((b - a) * part);
    }
}

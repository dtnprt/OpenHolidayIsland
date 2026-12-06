using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using OpenHolidayIsland.Core.Media;
using SDL;
using static SDL.SDL3;

namespace OpenHolidayIsland.App;

/// <summary>One SDL audio stream that pulls its samples from the <see cref="AudioMixer"/>.</summary>
internal sealed unsafe class SdlAudioOutput : IDisposable
{
    private const int ChunkSamples = 2048;

    private SDL_AudioStream* _stream;
    private GCHandle _handle;

    private SdlAudioOutput()
    {
    }

    /// <summary>Opens the default playback device; null (with a warning) if there is none.</summary>
    public static SdlAudioOutput? TryOpen(AudioMixer mixer)
    {
        if (!SDL_InitSubSystem(SDL_InitFlags.SDL_INIT_AUDIO))
        {
            Console.Error.WriteLine($"Kein Ton: {SDL_GetError()}");
            return null;
        }

        var output = new SdlAudioOutput { _handle = GCHandle.Alloc(mixer) };
        var spec = new SDL_AudioSpec
        {
            format = BitConverter.IsLittleEndian ? SDL_AudioFormat.SDL_AUDIO_S16LE : SDL_AudioFormat.SDL_AUDIO_S16BE,
            channels = AudioMixer.OutputChannels,
            freq = mixer.SampleRate,
        };
        output._stream = SDL_OpenAudioDeviceStream(
            SDL_AUDIO_DEVICE_DEFAULT_PLAYBACK, &spec, &Fill, GCHandle.ToIntPtr(output._handle));
        if (output._stream == null || !SDL_ResumeAudioStreamDevice(output._stream))
        {
            Console.Error.WriteLine($"Kein Ton: {SDL_GetError()}");
            output.Dispose();
            return null;
        }

        return output;
    }

    public void Dispose()
    {
        if (_stream != null)
        {
            SDL_DestroyAudioStream(_stream); // stops the callback before the handle is freed
            _stream = null;
        }

        if (_handle.IsAllocated)
        {
            _handle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void Fill(IntPtr userData, SDL_AudioStream* stream, int additional, int total)
    {
        if (GCHandle.FromIntPtr(userData).Target is not AudioMixer mixer)
        {
            return;
        }

        var chunk = stackalloc short[ChunkSamples];
        while (additional > 0)
        {
            var frames = Math.Min((additional + 3) / 4, ChunkSamples / AudioMixer.OutputChannels);
            var samples = new Span<short>(chunk, frames * AudioMixer.OutputChannels);
            mixer.Read(samples);
            var bytes = samples.Length * sizeof(short);
            if (!SDL_PutAudioStreamData(stream, (IntPtr)chunk, bytes))
            {
                return;
            }

            additional -= bytes;
        }
    }
}

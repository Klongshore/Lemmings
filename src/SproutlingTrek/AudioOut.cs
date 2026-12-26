using System.Runtime.InteropServices;
using SproutlingTrek.Core;
using static SproutlingTrek.Native;

namespace SproutlingTrek;

/// <summary>Streams the mixer to the default sound device with the classic waveOut API.</summary>
internal sealed unsafe class AudioOut : IDisposable
{
    private const int BufferCount = 4;
    private const int SamplesPerBuffer = 768;

    private readonly Mixer _mixer;
    private readonly Thread? _thread;
    private volatile bool _running;
    private IntPtr _device;
    private readonly WAVEHDR*[] _headers = new WAVEHDR*[BufferCount];
    private readonly short[] _scratch = new short[SamplesPerBuffer];

    public AudioOut(Mixer mixer)
    {
        _mixer = mixer;
        try
        {
            var fmt = new WAVEFORMATEX
            {
                wFormatTag = 1,
                nChannels = 1,
                nSamplesPerSec = SoundSynth.SampleRate,
                nAvgBytesPerSec = SoundSynth.SampleRate * 2,
                nBlockAlign = 2,
                wBitsPerSample = 16,
                cbSize = 0,
            };
            if (waveOutOpen(out _device, WAVE_MAPPER, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
            {
                _device = IntPtr.Zero;
                return;
            }
            for (int i = 0; i < BufferCount; i++)
            {
                var h = (WAVEHDR*)Marshal.AllocHGlobal(sizeof(WAVEHDR));
                *h = default;
                h->lpData = Marshal.AllocHGlobal(SamplesPerBuffer * 2);
                h->dwBufferLength = SamplesPerBuffer * 2;
                waveOutPrepareHeader(_device, h, (uint)sizeof(WAVEHDR));
                h->dwFlags |= WHDR_DONE; // treat as free
                _headers[i] = h;
            }
            _running = true;
            _thread = new Thread(Pump) { IsBackground = true, Name = "Audio", Priority = ThreadPriority.AboveNormal };
            _thread.Start();
        }
        catch (DllNotFoundException) { _device = IntPtr.Zero; }
        catch (EntryPointNotFoundException) { _device = IntPtr.Zero; }
    }

    private void Pump()
    {
        while (_running)
        {
            bool wrote = false;
            for (int i = 0; i < BufferCount; i++)
            {
                var h = _headers[i];
                if ((Volatile.Read(ref h->dwFlags) & WHDR_DONE) == 0) continue;
                _mixer.Fill(_scratch);
                fixed (short* src = _scratch)
                    Buffer.MemoryCopy(src, (void*)h->lpData, SamplesPerBuffer * 2, SamplesPerBuffer * 2);
                h->dwFlags &= ~WHDR_DONE;
                waveOutWrite(_device, h, (uint)sizeof(WAVEHDR));
                wrote = true;
            }
            if (!wrote) Thread.Sleep(4);
        }
    }

    public void Dispose()
    {
        if (_device == IntPtr.Zero) return;
        _running = false;
        _thread?.Join(500);
        waveOutReset(_device);
        for (int i = 0; i < BufferCount; i++)
        {
            var h = _headers[i];
            if (h == null) continue;
            waveOutUnprepareHeader(_device, h, (uint)sizeof(WAVEHDR));
            Marshal.FreeHGlobal(h->lpData);
            Marshal.FreeHGlobal((IntPtr)h);
        }
        waveOutClose(_device);
        _device = IntPtr.Zero;
    }
}

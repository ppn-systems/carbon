// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Silk.NET.OpenAL;
using Silk.NET.OpenAL.Extensions.Enumeration;

namespace Carbon.Graphics.Audio.Backend;

/// <summary>
/// OpenAL Soft output through Silk.NET (ADR-057). Voices are relative sources with the distance model disabled: the
/// engine computes 2D pan and attenuation itself, the backend only places the source on a unit circle around the
/// listener. All calls must come from the thread that created it (the game loop).
/// </summary>
public sealed unsafe class OpenAlAudioBackend : IAudioBackend
{
    private const int OutputLimiterSoft = 0x199A;

    private const int BuffersPerStream = 4;

    // ALC_ALL_DEVICES_SPECIFIER: with ALC_ENUMERATE_ALL_EXT it names every output, where the basic list names only the library.
    private const GetEnumerationContextStringList AllDevicesSpecifiers = (GetEnumerationContextStringList)0x1013;

    private readonly ALContext _alc;
    private readonly AL _al;
    private readonly Device* _device;
    private readonly Context* _context;
    private readonly uint[] _voices;
    private readonly uint[] _streamSources;
    private readonly uint[][] _streamBuffers;
    private readonly Stack<uint>[] _freeStreamBuffers;
    private readonly BufferFormat[] _streamFormat;
    private readonly int[] _streamRate;
    private readonly List<uint> _clips = [];
    private bool _disposed;

    private OpenAlAudioBackend(ALContext alc, AL al, Device* device, Context* context, string deviceName, int voiceCount, int streamCount)
    {
        _alc = alc;
        _al = al;
        _device = device;
        _context = context;
        this.DeviceName = deviceName;
        _al.DistanceModel(DistanceModel.None);
        _voices = new uint[voiceCount];
        for (int i = 0; i < voiceCount; i++)
        {
            _voices[i] = _al.GenSource();
            _al.SetSourceProperty(_voices[i], SourceBoolean.SourceRelative, true);
        }

        _streamSources = new uint[streamCount];
        _streamBuffers = new uint[streamCount][];
        _freeStreamBuffers = new Stack<uint>[streamCount];
        _streamFormat = new BufferFormat[streamCount];
        _streamRate = new int[streamCount];
        for (int i = 0; i < streamCount; i++)
        {
            _streamSources[i] = _al.GenSource();
            _al.SetSourceProperty(_streamSources[i], SourceBoolean.SourceRelative, true);
            _streamBuffers[i] = _al.GenBuffers(BuffersPerStream);
            _freeStreamBuffers[i] = new Stack<uint>(BuffersPerStream);
        }
    }

    /// <inheritdoc />
    public bool IsAvailable => true;

    /// <inheritdoc />
    public string DeviceName { get; }

    /// <summary>Lists output device names, or an empty list when OpenAL is unavailable.</summary>
    /// <returns>Device names.</returns>
    public static string[] ListDevices()
    {
        try
        {
            ALContext alc = ALContext.GetApi(true);
            if (alc.TryGetExtension(null, out Enumeration enumeration))
            {
                return ReadDeviceList(alc.IsExtensionPresent(null, "ALC_ENUMERATE_ALL_EXT"), enumeration.GetStringList);
            }
        }
        catch (Exception ex) when (IsNativeLoadFailure(ex))
        {
            // No OpenAL runtime: nothing to list.
        }

        return [];
    }

    /// <summary>Reads the fullest device list the library offers: every output, or else the basic list.</summary>
    internal static string[] ReadDeviceList(bool enumeratesAll, Func<GetEnumerationContextStringList, IEnumerable<string>> read) =>
        [.. read(enumeratesAll ? AllDevicesSpecifiers : GetEnumerationContextStringList.DeviceSpecifiers)];

    /// <summary>Opens <paramref name="deviceName"/> (or the system default).</summary>
    /// <param name="deviceName">Device name; empty or <see langword="null"/> for the default device.</param>
    /// <param name="voiceCount">Voice slots to allocate.</param>
    /// <param name="streamCount">Stream slots to allocate.</param>
    /// <param name="backend">The opened backend.</param>
    /// <param name="error">Why opening failed.</param>
    /// <returns><see langword="true"/> when a device and context were created.</returns>
    public static bool TryCreate(string? deviceName, int voiceCount, int streamCount, out OpenAlAudioBackend? backend, out string error)
    {
        backend = null;
        error = string.Empty;
        try
        {
            ALContext alc = ALContext.GetApi(true);
            AL al = AL.GetApi(true);
            string? requested = string.IsNullOrWhiteSpace(deviceName) ? null : deviceName;
            Device* device = alc.OpenDevice(requested);
            if (device == null && requested is not null)
            {
                device = alc.OpenDevice(null);
            }

            if (device == null)
            {
                error = "no audio output device";
                return false;
            }

            // Ask OpenAL Soft for its output limiter explicitly (ALC_SOFT_output_limiter); ignored where unsupported.
            int* attributes = stackalloc int[] { OutputLimiterSoft, 1, 0 };
            Context* context = alc.CreateContext(device, attributes);
            if (context == null || !alc.MakeContextCurrent(context))
            {
                if (context != null)
                {
                    alc.DestroyContext(context);
                }

                _ = alc.CloseDevice(device);
                error = "could not create an OpenAL context";
                return false;
            }

            string name = alc.GetContextProperty(device, GetContextString.DeviceSpecifier) ?? requested ?? string.Empty;
            backend = new OpenAlAudioBackend(alc, al, device, context, name, voiceCount, streamCount);
            return true;
        }
        catch (Exception ex) when (IsNativeLoadFailure(ex))
        {
            error = ex.Message;
            return false;
        }
    }

    /// <inheritdoc />
    public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate)
    {
        if (pcm.IsEmpty)
        {
            return -1;
        }

        uint buffer = _al.GenBuffer();
        fixed (short* data = pcm)
        {
            _al.BufferData(buffer, channels == 2 ? BufferFormat.Stereo16 : BufferFormat.Mono16, data, pcm.Length * sizeof(short), sampleRate);
        }

        _clips.Add(buffer);
        return _clips.Count - 1;
    }

    /// <inheritdoc />
    public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping)
    {
        if ((uint)voice >= (uint)_voices.Length || (uint)clip >= (uint)_clips.Count)
        {
            return;
        }

        uint source = _voices[voice];
        _al.SourceStop(source);
        _al.SetSourceProperty(source, SourceInteger.Buffer, _clips[clip]);
        _al.SetSourceProperty(source, SourceBoolean.Looping, looping);
        _al.SetSourceProperty(source, SourceFloat.Pitch, pitch);
        this.UpdateVoice(voice, gain, pan);
        _al.SourcePlay(source);
    }

    /// <inheritdoc />
    public void UpdateVoice(int voice, float gain, float pan)
    {
        if ((uint)voice >= (uint)_voices.Length)
        {
            return;
        }

        uint source = _voices[voice];
        _al.SetSourceProperty(source, SourceFloat.Gain, gain);
        this.SetPan(source, pan);
    }

    /// <inheritdoc />
    public void StopVoice(int voice)
    {
        if ((uint)voice < (uint)_voices.Length)
        {
            _al.SourceStop(_voices[voice]);
        }
    }

    /// <inheritdoc />
    public bool IsVoicePlaying(int voice)
    {
        if ((uint)voice >= (uint)_voices.Length)
        {
            return false;
        }

        _al.GetSourceProperty(_voices[voice], GetSourceInteger.SourceState, out int state);
        return (SourceState)state == SourceState.Playing;
    }

    /// <inheritdoc />
    public void StartStream(int stream, int channels, int sampleRate)
    {
        this.StopStream(stream);
        _streamFormat[stream] = channels == 2 ? BufferFormat.Stereo16 : BufferFormat.Mono16;
        _streamRate[stream] = sampleRate;
    }

    /// <inheritdoc />
    public int FreeStreamBuffers(int stream)
    {
        uint source = _streamSources[stream];
        _al.GetSourceProperty(source, GetSourceInteger.BuffersProcessed, out int processed);
        if (processed > 0)
        {
            uint* done = stackalloc uint[BuffersPerStream];
            int count = Math.Min(processed, BuffersPerStream);
            _al.SourceUnqueueBuffers(source, count, done);
            for (int i = 0; i < count; i++)
            {
                _freeStreamBuffers[stream].Push(done[i]);
            }
        }

        return _freeStreamBuffers[stream].Count;
    }

    /// <inheritdoc />
    public void QueueStream(int stream, ReadOnlySpan<short> pcm)
    {
        if (pcm.IsEmpty || !_freeStreamBuffers[stream].TryPop(out uint buffer))
        {
            return;
        }

        uint source = _streamSources[stream];
        fixed (short* data = pcm)
        {
            _al.BufferData(buffer, _streamFormat[stream], data, pcm.Length * sizeof(short), _streamRate[stream]);
        }

        _al.SourceQueueBuffers(source, 1, &buffer);
        _al.GetSourceProperty(source, GetSourceInteger.SourceState, out int state);
        if ((SourceState)state != SourceState.Playing)
        {
            _al.SourcePlay(source);
        }
    }

    /// <inheritdoc />
    public void SetStreamGain(int stream, float gain) => _al.SetSourceProperty(_streamSources[stream], SourceFloat.Gain, gain);

    /// <inheritdoc />
    public void StopStream(int stream)
    {
        uint source = _streamSources[stream];
        _al.SourceStop(source);
        _al.SetSourceProperty(source, SourceInteger.Buffer, 0u);
        Stack<uint> free = _freeStreamBuffers[stream];
        free.Clear();
        foreach (uint buffer in _streamBuffers[stream])
        {
            free.Push(buffer);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // A newer backend may own the current context (device change, mod reload): delete in ours, then give it back.
        Context* current = _alc.GetCurrentContext();
        _ = _alc.MakeContextCurrent(_context);
        foreach (uint source in _voices)
        {
            _al.SourceStop(source);
            _al.DeleteSource(source);
        }

        for (int i = 0; i < _streamSources.Length; i++)
        {
            _al.SourceStop(_streamSources[i]);
            _al.DeleteSource(_streamSources[i]);
            _al.DeleteBuffers(_streamBuffers[i]);
        }

        foreach (uint clip in _clips)
        {
            _al.DeleteBuffer(clip);
        }

        _ = _alc.MakeContextCurrent(current == _context ? null : current);
        _alc.DestroyContext(_context);
        _ = _alc.CloseDevice(_device);
        _al.Dispose();
        _alc.Dispose();
    }

    private static bool IsNativeLoadFailure(Exception ex) =>
        ex is DllNotFoundException or EntryPointNotFoundException or FileNotFoundException or InvalidOperationException or TypeInitializationException or BadImageFormatException;

    private void SetPan(uint source, float pan)
    {
        float p = Math.Clamp(pan, -1f, 1f);
        _al.SetSourceProperty(source, SourceVector3.Position, p, 0f, -MathF.Sqrt(1f - (p * p)));
    }
}

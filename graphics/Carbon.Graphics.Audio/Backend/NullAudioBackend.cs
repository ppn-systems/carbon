// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Graphics.Audio.Backend;

/// <summary>Silent backend used when no output device can be opened (ADR-057): every call is a no-op.</summary>
public sealed class NullAudioBackend : IAudioBackend
{
    /// <inheritdoc />
    public bool IsAvailable => false;

    /// <inheritdoc />
    public string DeviceName => string.Empty;

    /// <inheritdoc />
    public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate) => -1;

    /// <inheritdoc />
    public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping)
    {
    }

    /// <inheritdoc />
    public void UpdateVoice(int voice, float gain, float pan)
    {
    }

    /// <inheritdoc />
    public void StopVoice(int voice)
    {
    }

    /// <inheritdoc />
    public bool IsVoicePlaying(int voice) => false;

    /// <inheritdoc />
    public void StartStream(int stream, int channels, int sampleRate)
    {
    }

    /// <inheritdoc />
    public int FreeStreamBuffers(int stream) => 0;

    /// <inheritdoc />
    public void QueueStream(int stream, ReadOnlySpan<short> pcm)
    {
    }

    /// <inheritdoc />
    public void SetStreamGain(int stream, float gain)
    {
    }

    /// <inheritdoc />
    public void StopStream(int stream)
    {
    }

    /// <inheritdoc />
    public void Dispose()
    {
    }
}

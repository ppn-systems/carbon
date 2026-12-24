// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Audio.Backend;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>An output that counts the voices started. Hand-written because a substitute cannot take a <c>Span</c>.</summary>
internal sealed class CountingAudioBackend : IAudioBackend
{
    public int VoicesStarted { get; private set; }

    public bool IsAvailable => true;

    public string DeviceName => "counting";

    public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate) => 1;

    public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping) => this.VoicesStarted++;

    public void UpdateVoice(int voice, float gain, float pan)
    {
    }

    public void StopVoice(int voice)
    {
    }

    public bool IsVoicePlaying(int voice) => false;

    public void StartStream(int stream, int channels, int sampleRate)
    {
    }

    public int FreeStreamBuffers(int stream) => 0;

    public void QueueStream(int stream, ReadOnlySpan<short> pcm)
    {
    }

    public void SetStreamGain(int stream, float gain)
    {
    }

    public void StopStream(int stream)
    {
    }

    public void Dispose()
    {
    }
}

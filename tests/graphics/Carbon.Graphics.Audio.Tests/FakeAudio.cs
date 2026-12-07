// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Decoding;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>Recording backend: voices "play" until stopped, streams always accept one buffer.</summary>
internal sealed class FakeAudioBackend : IAudioBackend
{
    private readonly bool[] _playing = new bool[64];

    public bool IsAvailable => true;

    public string DeviceName => "fake";

    public int ClipCount { get; private set; }

    public int PlayCount { get; private set; }

    public int StopCount { get; private set; }

    public float LastGain { get; private set; }

    public float LastPan { get; private set; }

    public float LastPitch { get; private set; }

    public int LastClip { get; private set; }

    public float[] StreamGain { get; } = new float[4];

    public int QueuedChunks { get; private set; }

    public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate) => this.ClipCount++;

    public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping)
    {
        _playing[voice] = true;
        this.PlayCount++;
        this.LastClip = clip;
        this.LastGain = gain;
        this.LastPitch = pitch;
        this.LastPan = pan;
    }

    public void UpdateVoice(int voice, float gain, float pan)
    {
        this.LastGain = gain;
        this.LastPan = pan;
    }

    public void StopVoice(int voice)
    {
        _playing[voice] = false;
        this.StopCount++;
    }

    public bool IsVoicePlaying(int voice) => _playing[voice];

    public void Finish(int voice) => _playing[voice] = false;

    public void StartStream(int stream, int channels, int sampleRate)
    {
    }

    public int FreeStreamBuffers(int stream) => 1;

    public void QueueStream(int stream, ReadOnlySpan<short> pcm) => this.QueuedChunks++;

    public void SetStreamGain(int stream, float gain) => this.StreamGain[stream] = gain;

    public void StopStream(int stream) => this.StreamGain[stream] = 0f;

    public void Dispose()
    {
    }
}

/// <summary>Assets that decode to a short silent clip and an endless silent stream.</summary>
internal sealed class FakeAssetSource : IAudioAssetSource
{
    public List<string> Opened { get; } = [];

    public bool TryLoadClip(string file, out PcmClip clip)
    {
        clip = new PcmClip(new short[64], 1, 22050);
        return true;
    }

    public IPcmSource? OpenStream(string file)
    {
        this.Opened.Add(file);
        return new SilentSource();
    }

    private sealed class SilentSource : IPcmSource
    {
        public int Channels => 2;

        public int SampleRate => 44100;

        public int Read(Span<short> destination)
        {
            destination.Clear();
            return destination.Length;
        }

        public void Dispose()
        {
        }
    }
}

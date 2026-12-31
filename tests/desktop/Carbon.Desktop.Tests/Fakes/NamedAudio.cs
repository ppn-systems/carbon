// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using Carbon.Desktop.Audio.Playback;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Testing;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>
/// The shipped catalog over an output that remembers which files were started: every clip carries the number of its file
/// as its first sample. Voices play until they are stopped.
/// </summary>
internal sealed class NamedAudio : IAudioBackend, IAudioAssetSource
{
    private readonly List<string> _files = [];
    private readonly List<string> _clips = [];
    private readonly bool[] _playing = new bool[64];
    private readonly float[] _streamGain = new float[4];

    private NamedAudio()
    {
        AudioCatalog catalog = AudioCatalog.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "audio", "audio.json")));
#pragma warning disable CA2000 // GameAudio owns the engine, the engine owns the backend (this).
        this.Audio = GameAudio.FromEngine(new AudioEngine(this, catalog, this));
#pragma warning restore CA2000
        this.Audio.Engine.LoadClips();
    }

    public GameAudio Audio { get; }

    /// <summary>Gets the file of every voice started, without folders or extension.</summary>
    public List<string> Started { get; } = [];

    /// <summary>Gets the gain of every voice started.</summary>
    public List<float> Gains { get; } = [];

    public List<float> Pitches { get; } = [];

    /// <summary>Gets the stereo position of every voice started (negative is left).</summary>
    public List<float> Pans { get; } = [];

    public int VoicesStopped { get; private set; }

    /// <summary>Gets the gain last set on the loudest music stream.</summary>
    public float MusicGain => MathF.Max(_streamGain[0], _streamGain[1]);

    public bool IsAvailable => true;

    public string DeviceName => "named";

    public static NamedAudio Create() => new();

    public int Count(string prefix)
    {
        int count = 0;
        foreach (string name in this.Started)
        {
            count += name.StartsWith(prefix, StringComparison.Ordinal) ? 1 : 0;
        }

        return count;
    }

    public bool TryLoadClip(string file, out PcmClip clip)
    {
        lock (_files)
        {
            _files.Add(file);
            clip = new PcmClip([(short)(_files.Count - 1)], 1, 44100);
        }

        return true;
    }

    public IPcmSource? OpenStream(string file) => new Silence();

    public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate)
    {
        lock (_files)
        {
            _clips.Add(Path.GetFileNameWithoutExtension(_files[pcm[0]]));
        }

        return _clips.Count - 1;
    }

    public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping)
    {
        _playing[voice] = true;
        this.Started.Add(_clips[clip]);
        this.Gains.Add(gain);
        this.Pitches.Add(pitch);
        this.Pans.Add(pan);
    }

    public void UpdateVoice(int voice, float gain, float pan)
    {
    }

    public void StopVoice(int voice)
    {
        _playing[voice] = false;
        this.VoicesStopped++;
    }

    public bool IsVoicePlaying(int voice) => _playing[voice];

    public void StartStream(int stream, int channels, int sampleRate)
    {
    }

    public int FreeStreamBuffers(int stream) => 0;

    public void QueueStream(int stream, ReadOnlySpan<short> pcm)
    {
    }

    public void SetStreamGain(int stream, float gain) => _streamGain[stream] = gain;

    public void StopStream(int stream) => _streamGain[stream] = 0f;

    public void Dispose()
    {
    }

    private sealed class Silence : IPcmSource
    {
        public int Channels => 2;

        public int SampleRate => 44100;

        public int Read(Span<short> destination) => destination.Length;

        public void Dispose()
        {
        }
    }
}

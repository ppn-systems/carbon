// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json.Nodes;
using Carbon.Desktop.Audio.Playback;
using Carbon.Graphics.Audio;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;
using Carbon.Testing;

namespace Carbon.Desktop.Tests.SoundRun;

/// <summary>
/// The output of the recorded run. Its catalogue is the shipped one with each cue on one file named after its id, no
/// jitter and pitch 1, so that no draw of lots shows. A one-shot ends after <see cref="OneShotSeconds"/>.
/// </summary>
internal sealed class SoundRunOutput : IAudioBackend, IAudioAssetSource
{
    private const float OneShotSeconds = 0.4f;
    private const int Voices = 64;

    private readonly List<string> _files = [];
    private readonly List<string> _clips = [];
    private readonly string?[] _playing = new string?[Voices];
    private readonly float[] _left = new float[Voices];
    private readonly StringBuilder _written = new();

    private SoundRunOutput()
    {
        JsonNode root = JsonNode.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "audio", "audio.json")))!;
        foreach (JsonNode? node in root["cues"]!.AsArray())
        {
            JsonObject cue = node!.AsObject();
            cue["files"] = new JsonArray(cue["id"]!.GetValue<string>() + ".ogg");
            cue["pitchMin"] = 1;
            cue["pitchMax"] = 1;
            cue["volumeJitter"] = 0;
        }

#pragma warning disable CA2000 // GameAudio owns the engine, the engine owns the backend (this).
        this.Audio = GameAudio.FromEngine(new AudioEngine(this, AudioCatalog.Parse(root.ToJsonString()), this));
#pragma warning restore CA2000
        this.Audio.Engine.LoadClips();
    }

    public GameAudio Audio { get; }

    public bool IsAvailable => true;

    public string DeviceName => "recorded";

    public static SoundRunOutput Create() => new();

    public void Write(string line) => _written.Append(line).Append('\n');

    public override string ToString() => _written.ToString();

    public void Pass(float seconds)
    {
        for (int i = 0; i < Voices; i++)
        {
            _left[i] -= seconds;
        }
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
        _playing[voice] = _clips[clip];
        _left[voice] = looping ? float.PositiveInfinity : OneShotSeconds;
        this.Write(string.Create(CultureInfo.InvariantCulture, $"  {(looping ? "loop" : "play")} {_clips[clip]} {gain:0.00} {pan:+0.00;-0.00;0.00}"));
    }

    public void UpdateVoice(int voice, float gain, float pan)
    {
    }

    public void StopVoice(int voice)
    {
        if (_playing[voice] is { } name && _left[voice] > 0f)
        {
            this.Write("  stop " + name);
        }

        _playing[voice] = null;
    }

    public bool IsVoicePlaying(int voice) => _playing[voice] is not null && _left[voice] > 0f;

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

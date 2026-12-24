// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Decoding;

namespace Carbon.Graphics.Audio.Streaming;

/// <summary>
/// Two backend streams that crossfade between looping tracks (ADR-057): the new track fades in on the idle stream
/// while the current one fades out. Used for music and for ambience beds. Allocation-free per frame; opening a track
/// allocates once.
/// </summary>
internal sealed class StreamDeck : IDisposable
{
    /// <summary>Frames per queued chunk (about 93 ms at 44.1 kHz).</summary>
    internal const int ChunkFrames = 4096;

    private readonly IAudioAssetSource _assets;
    private readonly int _firstStream;
    private readonly Lane[] _lanes = [new Lane(), new Lane()];
    private readonly short[] _scratch = new short[ChunkFrames * 2];
    private IAudioBackend _backend;
    private int _active = -1;

    public StreamDeck(IAudioBackend backend, IAudioAssetSource assets, int firstStream)
    {
        _backend = backend;
        _assets = assets;
        _firstStream = firstStream;
    }

    /// <summary>Gets the cue fading in or playing (null when silent or fading out).</summary>
    public AudioCue? Current => _active >= 0 ? _lanes[_active].Cue : null;

    /// <summary>
    /// Crossfades to <paramref name="cue"/> (null fades everything out). Same cue again is a no-op, and a cue that is still
    /// fading out comes back from where it is instead of starting over.
    /// </summary>
    /// <param name="cue">Target track.</param>
    /// <param name="fadeSeconds">Crossfade length.</param>
    /// <param name="random">Picks one of the cue's files.</param>
    public void Play(AudioCue? cue, float fadeSeconds, Random random)
    {
        if (ReferenceEquals(this.Current, cue))
        {
            return;
        }

        float rate = 1f / MathF.Max(0.05f, fadeSeconds);
        if (_active >= 0)
        {
            _lanes[_active].Target = 0f;
            _lanes[_active].Rate = rate;
        }

        if (cue is null || cue.Files.Count == 0)
        {
            _active = -1;
            return;
        }

        for (int i = 0; i < _lanes.Length; i++)
        {
            if (_lanes[i].Source is not null && ReferenceEquals(_lanes[i].Cue, cue))
            {
                _lanes[i].Target = 1f;
                _lanes[i].Rate = rate;
                _active = i;
                return;
            }
        }

        int next = _active == 0 ? 1 : 0;
        Lane lane = _lanes[next];
        this.StopLane(next);
        IPcmSource? source = _assets.OpenStream(cue.Files[random.Next(cue.Files.Count)]);
        if (source is null)
        {
            _active = -1;
            return;
        }

        lane.Source = source;
        lane.Cue = cue;
        lane.Level = 0f;
        lane.Target = 1f;
        lane.Rate = rate;
        lane.Primed = false;
        _backend.StartStream(_firstStream + next, source.Channels, source.SampleRate);
        _backend.SetStreamGain(_firstStream + next, 0f);
        _active = next;
    }

    /// <summary>Advances fades, refills queued audio and applies gains.</summary>
    /// <param name="dt">Seconds since last update.</param>
    /// <param name="busGain">Effective bus gain.</param>
    public void Update(float dt, float busGain)
    {
        for (int i = 0; i < _lanes.Length; i++)
        {
            Lane lane = _lanes[i];
            if (lane.Source is null || lane.Cue is null)
            {
                continue;
            }

            float step = lane.Rate * dt;
            lane.Level = lane.Level < lane.Target ? MathF.Min(lane.Target, lane.Level + step) : MathF.Max(lane.Target, lane.Level - step);
            if (lane.Level <= 0f && lane.Target <= 0f)
            {
                this.StopLane(i);
                continue;
            }

            int stream = _firstStream + i;
            // Fill every buffer once when a lane starts, then decode at most one chunk per frame to avoid hitches.
            int free = _backend.FreeStreamBuffers(stream);
            if (lane.Primed)
            {
                free = Math.Min(free, 1);
            }

            lane.Primed = true;
            int samples = ChunkFrames * lane.Source.Channels;
            for (int b = 0; b < free; b++)
            {
                int n = lane.Source.Read(_scratch.AsSpan(0, samples));
                if (n <= 0)
                {
                    break;
                }

                _backend.QueueStream(stream, _scratch.AsSpan(0, n));
            }

            _backend.SetStreamGain(stream, lane.Level * lane.Cue.Volume * busGain);
        }
    }

    /// <summary>Moves to a new backend (output device switch): the current track restarts there.</summary>
    /// <param name="backend">New backend.</param>
    /// <param name="random">Picks one of the cue's files.</param>
    public void Rebind(IAudioBackend backend, Random random)
    {
        AudioCue? current = this.Current;
        for (int i = 0; i < _lanes.Length; i++)
        {
            this.StopLane(i);
        }

        _active = -1;
        _backend = backend;
        this.Play(current, 0.5f, random);
    }

    public void Dispose()
    {
        for (int i = 0; i < _lanes.Length; i++)
        {
            this.StopLane(i);
        }
    }

    private void StopLane(int index)
    {
        Lane lane = _lanes[index];
        if (lane.Source is not null)
        {
            _backend.StopStream(_firstStream + index);
            lane.Source.Dispose();
        }

        lane.Source = null;
        lane.Cue = null;
        lane.Level = 0f;
        lane.Target = 0f;
        if (_active == index)
        {
            _active = -1;
        }
    }

    private sealed class Lane
    {
        public IPcmSource? Source { get; set; }

        public AudioCue? Cue { get; set; }

        public float Level { get; set; }

        public float Target { get; set; }

        public float Rate { get; set; } = 1f;

        public bool Primed { get; set; }
    }
}

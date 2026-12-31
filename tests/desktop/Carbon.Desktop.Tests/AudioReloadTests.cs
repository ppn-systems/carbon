// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using Carbon.Contracts.Common.Worlds;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Audio.Environment;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Graphics.Audio.Backend;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What plays goes on when the audio mods change.</summary>
public sealed class AudioReloadTests : IDisposable
{
    private const float FrameSeconds = 0.05f;

    private readonly string _overlay = Path.Combine(Path.GetTempPath(), $"carbon-audio-reload-{Guid.NewGuid():N}");
    private readonly List<OutputProbe> _outputs = [];
    private readonly GameAudio _audio;

    public AudioReloadTests()
    {
        _ = Directory.CreateDirectory(_overlay);
        _audio = GameAudio.Create(
            Path.Combine(RepositoryPaths.Root, "resources", "audio"),
            new AudioSettings(),
            _ =>
            {
                OutputProbe probe = new();
                _outputs.Add(probe);
                return probe;
            },
            static _ => { });
    }

    public void Dispose()
    {
        _audio.Dispose();
        Directory.Delete(_overlay, recursive: true);
    }

    [Fact]
    public void ReloadOverlays_InTheWorld_GoesOnWithMusicAmbienceAndLoops()
    {
        WorldSoundDirector director = new(_audio);
        WorldSoundFrame frame = Campfire();
        this.Run(director, frame);
        OutputProbe first = _outputs[0];
        first.Streams.Should().HaveCount(2, "one music and one ambience");
        first.Loops.Should().Be(1, "the campfire");

        _audio.ReloadOverlays([_overlay], new AudioSettings());
        this.Run(director, frame);

        _outputs.Should().HaveCount(2);
        _outputs[1].Streams.Should().HaveCount(2);
        _outputs[1].Loops.Should().Be(1);
    }

    [Fact]
    public void ReloadOverlays_AfterTheLoopEnded_DoesNotStartItAgain()
    {
        WorldSoundDirector director = new(_audio);
        WorldSoundFrame frame = Campfire();
        this.Run(director, frame);
        frame.Around = frame.Around with { Fires = default };
        this.Run(director, frame);

        _audio.ReloadOverlays([_overlay], new AudioSettings());
        this.Run(director, frame);

        _outputs[1].Loops.Should().Be(0);
    }

    [Fact]
    public void ReloadOverlays_OnTheTitle_StartsTheTitleMusicAgain()
    {
        _audio.PlayMusic(AudioCueIds.MusicMenu);

        _audio.ReloadOverlays([_overlay], new AudioSettings());

        _outputs[1].Streams.Should().ContainSingle();
    }

    private static WorldSoundFrame Campfire() => new()
    {
        Stance = new HeroStance { Biome = BiomeKind.LushPlains, Action = ActionState.None },
        Health = new HeroHealth(100f, 100f, Dead: false),
        Around = new Surroundings { WorldKind = WorldKind.Overworld, WorldId = "overworld", TileSize = 32f, Fires = new NearbyFires(null, Vector2.Zero) },
    };

    private void Run(WorldSoundDirector director, in WorldSoundFrame frame)
    {
        WorldSoundFrame current = frame;
        SpinWait.SpinUntil(
            () =>
            {
                director.Update(current, [], FrameSeconds);
                _audio.Update(FrameSeconds);
                return !_audio.IsLoading;
            },
            Eventually.Limit).Should().BeTrue("the clips load");
        director.Update(current, [], FrameSeconds);
        _audio.Update(FrameSeconds);
    }

    private sealed class OutputProbe : IAudioBackend
    {
        private readonly HashSet<int> _loops = [];
        private int _clips;

        public HashSet<int> Streams { get; } = [];

        public int Loops => _loops.Count;

        public bool IsAvailable => false;

        public string DeviceName => "probe";

        public int LoadClip(ReadOnlySpan<short> pcm, int channels, int sampleRate) => _clips++;

        public void PlayVoice(int voice, int clip, float gain, float pitch, float pan, bool looping)
        {
            _ = _loops.Remove(voice);
            if (looping)
            {
                _ = _loops.Add(voice);
            }
        }

        public void UpdateVoice(int voice, float gain, float pan)
        {
        }

        public void StopVoice(int voice) => _ = _loops.Remove(voice);

        public bool IsVoicePlaying(int voice) => _loops.Contains(voice);

        public void StartStream(int stream, int channels, int sampleRate) => _ = this.Streams.Add(stream);

        public int FreeStreamBuffers(int stream) => 0;

        public void QueueStream(int stream, ReadOnlySpan<short> pcm)
        {
        }

        public void SetStreamGain(int stream, float gain)
        {
        }

        public void StopStream(int stream) => _ = this.Streams.Remove(stream);

        public void Dispose()
        {
            _loops.Clear();
            this.Streams.Clear();
        }
    }
}

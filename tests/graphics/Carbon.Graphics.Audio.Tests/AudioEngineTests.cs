// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Graphics.Audio.Backend;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Graphics.Audio.Voices;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

public sealed class AudioEngineTests
{
    private static AudioCatalog Catalog() => new(
    [
        Cue("hit", spatial: true, cooldown: 0.05f),
        Cue("ui", bus: AudioBus.Ui),
        Cue("loop", spatial: true, loop: true),
        Cue("low", priority: 10),
        Cue("high", priority: 90),
        new AudioCue { Id = "music_a", Files = Files("a.ogg"), Bus = AudioBus.Music, Stream = true },
        new AudioCue { Id = "music_b", Files = Files("b.ogg"), Bus = AudioBus.Music, Stream = true },
        new AudioCue { Id = "amb", Files = Files("amb.ogg"), Bus = AudioBus.Ambience, Stream = true },
    ]);

    [Fact]
    public void Play_NoDevice_NullBackendNeverThrows()
    {
        using NullAudioBackend silent = new();
        using AudioEngine engine = new(silent, Catalog(), new FakeAssetSource());
        Action act = () =>
        {
            engine.LoadClips();
            engine.Play("ui");
            engine.PlayAt("hit", new Vector2(10f, 0f));
            engine.Play("unknown_cue");
            engine.PlayMusic("music_a");
            engine.PlayAmbience("amb");
            engine.Update(0.016f);
            engine.PlayMusic(null);
            engine.Update(5f);
        };

        act.Should().NotThrow();
        engine.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void TryCreate_WithoutDeviceOrRuntime_ReturnsFalseOrOpensWithoutThrowing()
    {
        Action act = () =>
        {
            if (OpenAlAudioBackend.TryCreate("no such device", 4, AudioEngine.StreamCount, out OpenAlAudioBackend? backend, out _))
            {
                backend!.Dispose();
            }

            _ = OpenAlAudioBackend.ListDevices();
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void PlayAt_OutOfRange_IsCulled_InRange_IsPannedByListener()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();
        engine.ListenerPosition = new Vector2(1000f, 0f);

        engine.PlayAt("hit", new Vector2(5000f, 0f)).IsAssigned.Should().BeFalse();
        engine.PlayAt("hit", new Vector2(1300f, 0f)).IsAssigned.Should().BeTrue();
        backend.LastPan.Should().BeGreaterThan(0f);
    }

    [Fact]
    public void Play_RespectsCueCooldown()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();

        engine.PlayAt("hit", Vector2.Zero).IsAssigned.Should().BeTrue();
        engine.PlayAt("hit", Vector2.Zero).IsAssigned.Should().BeFalse("inside 50 ms cooldown");
        engine.Update(0.06f);
        engine.PlayAt("hit", Vector2.Zero).IsAssigned.Should().BeTrue();
    }

    [Fact]
    public void Play_PoolFull_HigherPriorityStealsAndLowerIsRefused()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource(), voiceCapacity: 2);
        engine.LoadClips();
        AudioVoiceHandle low = engine.Play("low");
        _ = engine.Play("ui");

        AudioVoiceHandle high = engine.Play("high");

        high.IsAssigned.Should().BeTrue();
        engine.IsPlaying(low).Should().BeFalse("the lowest priority voice was stolen");
        engine.ActiveVoiceCount.Should().Be(2);
        backend.StopCount.Should().Be(1);
    }

    [Fact]
    public void Play_RefusedByFullPool_DoesNotSpendCooldown()
    {
        using FakeAudioBackend backend = new();
        AudioCatalog catalog = new(
        [
            Cue("high", priority: 90),
            new AudioCue { Id = "spam", Files = Files("spam.ogg"), Priority = 10, CooldownSeconds = 1f, MaxInstances = 8 },
        ]);
        using AudioEngine engine = new(backend, catalog, new FakeAssetSource(), voiceCapacity: 1);
        engine.LoadClips();
        AudioVoiceHandle high = engine.Play("high");

        engine.Play("spam").IsAssigned.Should().BeFalse("the only voice outranks it");
        engine.Stop(high);
        engine.Play("spam").IsAssigned.Should().BeTrue("a refused start must not burn the cooldown");
    }

    [Fact]
    public void Update_FinishedOneShotIsReleased_LoopStaysUntilStopped()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();
        AudioVoiceHandle shot = engine.Play("ui");
        AudioVoiceHandle loop = engine.PlayAt("loop", Vector2.Zero);
        backend.Finish(shot.Slot - 1);

        engine.Update(0.016f);

        engine.IsPlaying(shot).Should().BeFalse();
        engine.IsPlaying(loop).Should().BeTrue();
        engine.Stop(loop);
        engine.IsPlaying(loop).Should().BeFalse();
    }

    [Fact]
    public void Play_GainIsCueVolumeTimesBus_MuteSilences()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();
        engine.Mix.SetVolumePercent(AudioBus.Ui, 100);
        engine.Mix.SetVolumePercent(AudioBus.Master, 100);
        _ = engine.Play("ui");
        backend.LastGain.Should().BeApproximately(1f, 1e-5f);

        engine.Mix.MuteAll = true;
        engine.Update(0.016f);
        backend.LastGain.Should().Be(0f);
    }

    [Fact]
    public void PlayMusic_CrossfadesBetweenTracks()
    {
        using FakeAudioBackend backend = new();
        FakeAssetSource assets = new();
        using AudioEngine engine = new(backend, Catalog(), assets);
        engine.Mix.SetVolumePercent(AudioBus.Master, 100);
        engine.Mix.SetVolumePercent(AudioBus.Music, 100);
        engine.PlayMusic("music_a", fadeSeconds: 1f);
        for (int i = 0; i < 20; i++)
        {
            engine.Update(0.1f);
        }

        backend.StreamGain[0].Should().BeApproximately(1f, 1e-4f);
        engine.PlayMusic("music_b", fadeSeconds: 1f);
        engine.Update(0.25f);
        engine.Update(0.25f);
        backend.StreamGain[0].Should().BeApproximately(0.5f, 1e-4f, "old track halfway out");
        backend.StreamGain[1].Should().BeApproximately(0.5f, 1e-4f, "new track halfway in");
        engine.Update(0.25f);
        engine.Update(0.25f);
        engine.Update(0.25f);
        engine.CurrentMusic.Should().Be("music_b");
        backend.StreamGain[1].Should().BeApproximately(1f, 1e-4f);
        backend.QueuedChunks.Should().BeGreaterThan(0);

        engine.PlayMusic("music_b");
        assets.Opened.Should().HaveCount(2, "replaying the current track is a no-op");
    }

    [Fact]
    public void Update_SfxVoicesAboveLoadCap_AreScaledTogether_UiIsNot()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, new AudioCatalog([Cue("crowd"), Cue("ui", bus: AudioBus.Ui)]), new FakeAssetSource());
        engine.LoadClips();
        engine.Mix.SetVolumePercent(AudioBus.Sfx, 100);
        engine.Mix.SetVolumePercent(AudioBus.Ui, 100);
        for (int i = 0; i < 6; i++)
        {
            _ = engine.Play("crowd");
        }

        engine.Update(0.016f);
        engine.SfxLoadScale.Should().BeApproximately(CueVoices.MaxSfxLoad / 6f, 1e-5f, "six unit-gain SFX voices exceed the cap");
        backend.LastGain.Should().BeApproximately(CueVoices.MaxSfxLoad / 6f, 1e-5f);

        _ = engine.Play("ui");
        backend.LastGain.Should().BeApproximately(1f, 1e-5f, "the cap only applies to the SFX bus");
    }

    [Fact]
    public void Update_SfxVoicesUnderLoadCap_PlayAtFullGain()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, new AudioCatalog([Cue("crowd")]), new FakeAssetSource());
        engine.LoadClips();
        engine.Mix.SetVolumePercent(AudioBus.Sfx, 100);
        _ = engine.Play("crowd");
        _ = engine.Play("crowd");

        engine.Update(0.016f);

        engine.SfxLoadScale.Should().Be(1f);
        backend.LastGain.Should().BeApproximately(1f, 1e-5f);
    }

    [Fact]
    public void Play_DuckingCue_DipsMusicForTheClipThenRecovers()
    {
        using FakeAudioBackend backend = new();
        AudioCatalog catalog = new(
        [
            new AudioCue { Id = "sting", Files = Files("sting.ogg"), DuckDecibels = -6f },
            new AudioCue { Id = "music_a", Files = Files("a.ogg"), Bus = AudioBus.Music, Stream = true },
        ]);
        using AudioEngine engine = new(backend, catalog, new LongClipAssetSource(seconds: 0.5f));
        engine.LoadClips();
        engine.Mix.SetVolumePercent(AudioBus.Music, 100);
        engine.PlayMusic("music_a", fadeSeconds: 0.05f);
        engine.Update(0.1f);
        backend.StreamGain[0].Should().BeApproximately(1f, 1e-4f);

        AudioVoiceHandle sting = engine.Play("sting");
        engine.Update(0.1f);
        float floor = VolumeMath.DecibelsToLinear(-6f);
        engine.DuckLevel.Should().BeApproximately(floor, 1e-4f, "the attack is shorter than one frame here");
        backend.StreamGain[0].Should().BeApproximately(floor, 1e-4f);
        engine.Update(0.3f);
        engine.DuckLevel.Should().BeApproximately(floor, 1e-4f, "held while the 0.5 s clip plays");
        backend.Finish(sting.Slot - 1);

        engine.Update(0.2f);
        engine.Update(BedDuck.ReleaseSeconds);
        engine.DuckLevel.Should().Be(1f, "released after the clip ends");
    }

    [Fact]
    public void HoldBedDuck_LowersMusicUntilTheCallerStops()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();
        engine.HoldBedDuck(-4f, 0.25f);
        engine.Update(0.1f);
        engine.DuckLevel.Should().BeApproximately(VolumeMath.DecibelsToLinear(-4f), 1e-4f);

        engine.Update(0.25f);
        engine.Update(BedDuck.ReleaseSeconds);
        engine.DuckLevel.Should().Be(1f);
    }

    [Fact]
    public void PlayMusic_BackToATrackStillFadingOut_DoesNotOpenItAgain()
    {
        using FakeAudioBackend backend = new();
        FakeAssetSource assets = new();
        using AudioEngine engine = new(backend, Catalog(), assets);
        engine.Mix.SetVolumePercent(AudioBus.Music, 100);
        engine.PlayMusic("music_a", 1f);
        engine.Update(0.25f);
        engine.Update(0.25f);
        engine.Update(0.25f);
        engine.Update(0.25f);
        engine.PlayMusic("amb", 1f);
        engine.Update(0.25f);

        engine.PlayMusic("music_a", 1f);

        assets.Opened.Should().HaveCount(2, "one open per track; the first one is still there");
        engine.CurrentMusic.Should().Be("music_a");
        engine.Update(0.1f);
        backend.StreamGain[0].Should().BeApproximately(0.85f, 0.01f, "it rises from where it had faded to");
    }

    [Fact]
    public void Play_CueWithoutDuck_LeavesMusicAlone()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();
        _ = engine.Play("ui");
        engine.Update(0.1f);
        engine.DuckLevel.Should().Be(1f);
    }

    [Fact]
    public void Play_CueWithVariants_NeverRepeatsTheSameFileTwiceInARow()
    {
        using FakeAudioBackend backend = new();
        AudioCatalog catalog = new([new AudioCue { Id = "step", Files = Files("a.ogg", "b.ogg", "c.ogg"), MaxInstances = 8 }]);
        using AudioEngine engine = new(backend, catalog, new FakeAssetSource());
        engine.LoadClips();
        HashSet<int> seen = [];
        int previous = -1;
        for (int i = 0; i < 300; i++)
        {
            engine.Play("step").IsAssigned.Should().BeTrue();
            backend.LastClip.Should().NotBe(previous, $"play {i} repeated the previous variant");
            previous = backend.LastClip;
            seen.Add(previous);
            engine.StopAllVoices();
        }

        seen.Should().HaveCount(3, "every variant still gets picked");
    }

    [Fact]
    public void Update_SteadyState_AllocatesNothing()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = new(backend, Catalog(), new FakeAssetSource());
        engine.LoadClips();
        engine.PlayMusic("music_a", 0.5f);
        engine.PlayAmbience("amb", 0.5f);
        AudioVoiceHandle loop = engine.PlayAt("loop", new Vector2(40f, 0f));
        engine.Update(0.016f);

        AllocationResult window = AllocationProbe.Measure(500, warmupIterations: 500, frame =>
        {
            engine.ListenerPosition = new Vector2(frame % 50, 0f);
            engine.Move(loop, new Vector2(60f, frame % 30));
            _ = engine.PlayAt("hit", new Vector2(frame % 70, 0f));
            _ = engine.Play("ui");
            engine.Update(0.016f);
            backend.Advance(0.016);
        });

        window.Bytes.Should().Be(0, $"the mixer updates every frame ({window})");
    }

    private static AudioCue Cue(string id, AudioBus bus = AudioBus.Sfx, bool spatial = false, bool loop = false, int priority = 50, float cooldown = 0f) => new()
    {
        Id = id,
        Files = Files(id + ".ogg"),
        Bus = bus,
        Spatial = spatial,
        Loop = loop,
        Priority = priority,
        CooldownSeconds = cooldown,
        MaxDistance = 600f,
        MaxInstances = 8,
    };

    private static ReadOnlyCollection<string> Files(params string[] files) => Array.AsReadOnly(files);
}

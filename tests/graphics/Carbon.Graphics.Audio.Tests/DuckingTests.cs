// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.ObjectModel;
using Carbon.Graphics.Audio.Catalog;
using Carbon.Graphics.Audio.Mixing;
using Carbon.Graphics.Audio.Voices;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Audio.Tests;

/// <summary>Music and ambience are low exactly while a ducking voice plays, however that voice ends.</summary>
public sealed class DuckingTests
{
    [Fact]
    public void Stop_DuckingVoice_LetsMusicRise()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = Ducked(backend, out AudioVoiceHandle sting);

        engine.Stop(sting);

        Recover(engine);
        engine.DuckLevel.Should().Be(1f);
    }

    [Fact]
    public void Play_CueTakesTheDuckingVoicesSlot_LetsMusicRise()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = Ducked(backend, out AudioVoiceHandle sting);

        engine.Play("louder").IsAssigned.Should().BeTrue();

        engine.IsPlaying(sting).Should().BeFalse("the only voice was taken");
        Recover(engine);
        engine.DuckLevel.Should().Be(1f);
    }

    [Fact]
    public void StopAllVoices_DuckingVoice_LetsMusicRise()
    {
        using FakeAudioBackend backend = new();
        using AudioEngine engine = Ducked(backend, out _);

        engine.StopAllVoices();

        Recover(engine);
        engine.DuckLevel.Should().Be(1f);
    }

    // One voice, a sting that dips by 6 dB and lasts far longer than the test, already ducking.
    private static AudioEngine Ducked(FakeAudioBackend backend, out AudioVoiceHandle sting)
    {
        AudioCatalog catalog = new(
        [
            new AudioCue { Id = "sting", Files = Files("sting.ogg"), Priority = 50, DuckDecibels = -6f },
            new AudioCue { Id = "louder", Files = Files("louder.ogg"), Priority = 90 },
        ]);
        AudioEngine engine = new(backend, catalog, new LongClipAssetSource(seconds: 30f), voiceCapacity: 1);
        engine.LoadClips();
        sting = engine.Play("sting");
        engine.Update(0.1f);
        engine.DuckLevel.Should().BeLessThan(0.6f);
        return engine;
    }

    private static void Recover(AudioEngine engine)
    {
        // Longer than the release, in frames the engine does not clamp.
        for (float time = 0f; time < BedDuck.ReleaseSeconds; time += 0.1f)
        {
            engine.Update(0.1f);
        }
    }

    private static ReadOnlyCollection<string> Files(string file) => Array.AsReadOnly([file]);
}

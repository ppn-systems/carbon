// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Audio;
using Carbon.App.Audio.Playback;
using Carbon.App.Audio.Voices.World;
using Carbon.Maps.Biomes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

/// <summary>What the underworld is heard to do, and how its music wears thin.</summary>
public sealed class DreadVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Theory]
    [InlineData(SignKind.Steps, "dread_steps")]
    [InlineData(SignKind.Whisper, "dread_whisper")]
    [InlineData(SignKind.Shape, "dread_pass")]
    public void A_sign_is_heard_once_from_its_place(SignKind kind, string file)
    {
        DreadVoice voice = new(_stage.Audio);
        DreadView dread = Below(0f, new Sign(kind, new Vector2(300f, 0f), Vector2.Zero, 0f, 3f, 1u));

        voice.Update(in dread, Vector2.Zero, 0.1f);
        voice.Update(in dread, Vector2.Zero, 0.1f);

        _stage.Sound.Count(file).Should().Be(1);
        _stage.Sound.Pans[0].Should().BePositive("it comes from the right");
    }

    [Fact]
    public void A_fainter_sound_at_a_place_is_quieter_from_the_same_side()
    {
        // The same breath from the same place, each in its own stage: nothing but the strength differs.
        (float wholeGain, _) = Breath(1f);
        (float faintGain, float faintPan) = Breath(0.4f);
        VoiceStage silent = new();
        new DreadVoice(silent.Audio).Sound(SignKind.Breath, new Vector2(300f, 0f), Vector2.Zero, 0f);

        faintGain.Should().BeLessThan(wholeGain * 0.8f);
        faintPan.Should().BePositive("it still comes from the same side");
        silent.Sound.Count("dread_breath").Should().Be(0);
    }

    private static (float Gain, float Pan) Breath(float strength)
    {
        VoiceStage stage = new();
        new DreadVoice(stage.Audio).Sound(SignKind.Breath, new Vector2(300f, 0f), Vector2.Zero, strength);
        return (stage.Sound.Gains[0], stage.Sound.Pans[0]);
    }

    [Fact]
    public void A_creature_that_lies_hidden_is_heard_again_and_again()
    {
        DreadVoice voice = new(_stage.Audio);
        DreadView dread = Below(0f, default) with { Creature = new Vector2(100f, 0f) };

        for (int i = 0; i < 100; i++)
        {
            voice.Update(in dread, Vector2.Zero, 0.1f);
            _stage.Audio.Update(0.1f);
        }

        _stage.Sound.Count("dread_hidden").Should().BeGreaterThan(2);
    }

    [Fact]
    public void The_wind_of_a_deep_shaft_is_heard_near_it_and_from_its_side()
    {
        ShaftWindVoice wind = new(_stage.Audio);

        wind.Update(new Vector2(2000f, 0f), Vector2.Zero);
        wind.Update(null, Vector2.Zero);
        _stage.Sound.Count("shaft_wind").Should().Be(0, "it is too far, or there is none");

        wind.Update(new Vector2(300f, 0f), Vector2.Zero);
        wind.Update(new Vector2(300f, 0f), Vector2.Zero);

        _stage.Sound.Count("shaft_wind").Should().Be(1, "it is one loop");
        _stage.Sound.Pans[0].Should().BePositive();
        float far = _stage.Sound.Gains[0];
        wind.Update(null, Vector2.Zero);
        wind.Update(new Vector2(64f, 0f), Vector2.Zero);
        _stage.Sound.Gains[^1].Should().BeGreaterThan(far, "it grows as one comes nearer");
    }

    [Fact]
    public void The_music_wears_thin_with_dread_and_returns()
    {
        MusicVoice music = new(_stage.Audio);

        Play(music, 0f);
        string? whole = music.Music;
        Play(music, 0.5f);
        string? thin = music.Music;
        Play(music, 0.9f);
        string? gone = music.Music;
        Play(music, 0f);

        thin.Should().Be(AudioCueIds.MusicUnderworldThin);
        gone.Should().BeNull();
        music.Music.Should().Be(whole).And.NotBeNull();
    }

    [Fact]
    public void Music_does_not_waver_about_the_line_it_wore_thin_at()
    {
        MusicVoice music = new(_stage.Audio);

        Play(music, 0.4f);
        Play(music, 0.3f);

        music.Music.Should().Be(AudioCueIds.MusicUnderworldThin);
    }

    [Fact]
    public void An_audio_step_with_a_sign_running_allocates_nothing()
    {
        WorldSoundDirector director = new(_stage.Audio);
        WorldSoundFrame frame = default;
        Sign knock = new(SignKind.Knock, new Vector2(300f, 0f), Vector2.Zero, 0f, 3f, 1u);

        uint number = 1u;
        int heardAtWindow = 0;

        AllocationResult window = AllocationProbe.Measure(400, warmupIterations: 2000, _ =>
        {
            // A new knock every few frames, so that signs sound while it is measured.
            frame.Dread = Below(0.9f, knock with { Number = ++number / 20u }) with { Creature = new Vector2(64f, 0f) };
            director.Update(in frame, [], 0.05f);
            _stage.Audio.Update(0.05f);
            if (number == 2001u)
            {
                heardAtWindow = _stage.Sound.Count("dread_knock");
            }
        });

        _stage.Sound.Count("dread_knock").Should().BeGreaterThan(heardAtWindow, "signs sounded while it was measured");

        window.Bytes.Should().Be(0, $"the dread is heard every frame ({window})");
    }

    private static DreadView Below(float level, Sign sign) => new(true, level, sign, false);

    private static void Play(MusicVoice music, float level) =>
        music.Update(BiomeKind.GlowcapForest, default, dead: false, bossFight: false, 0.1f, Below(level, default));
}

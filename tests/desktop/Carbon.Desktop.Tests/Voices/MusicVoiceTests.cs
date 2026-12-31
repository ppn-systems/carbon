// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Voices.World;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class MusicVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Update_AfterAFight_KeepsCombatMusicForAWhileThenLetsItGo()
    {
        MusicVoice voice = new(_stage.Audio);

        voice.Fought();
        Play(voice);
        string? fighting = voice.Music;
        voice.Advance(MusicVoice.CombatLingerSeconds);
        Play(voice);

        fighting.Should().Be(AudioCueIds.MusicCombat);
        voice.Music.Should().NotBe(AudioCueIds.MusicCombat);
    }

    [Fact]
    public void Mourn_AtTheFrameOfDeath_PlaysItOnceAndStopsTheMusic()
    {
        MusicVoice voice = new(_stage.Audio);
        Play(voice);
        _ = _stage.Heard();

        voice.Mourn(dead: true, wasDead: false);
        int first = _stage.Heard().Length;
        voice.Mourn(dead: true, wasDead: true);

        (first > 0, voice.Music).Should().Be((true, null));
        _stage.Heard().Should().BeEmpty();
    }

    private static void Play(MusicVoice voice) =>
        voice.Update(BiomeKind.LushPlains, default, dead: false, bossFight: false, 0.1f);
}

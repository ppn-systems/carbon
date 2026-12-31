// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Audio.Playback;
using Carbon.Desktop.Audio.Voices.Combat;
using Carbon.Desktop.Audio.Voices.World;
using Carbon.Maps.Biomes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class BlowVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Landed_OnTheHero_HurtsAndCountsAsAFight()
    {
        MusicVoice music = new(_stage.Audio);
        BlowVoice voice = new(_stage.Audio, new ActorVoices(_stage.Audio), new BossVoice(_stage.Audio), music);
        StrikeImpactEvent hit = new(2, 1, Vector2.Zero, 5f, 50f, IsCritical: false, IsKilled: false, IsLocalAttacker: false, IsLocalVictim: true);

        voice.Landed(in hit);

        _stage.Heard().Should().Equal("player_hurt_1");
        music.Update(BiomeKind.LushPlains, default, dead: false, bossFight: false, 0.1f);
        music.Music.Should().Be(AudioCueIds.MusicCombat);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Audio;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class BlowVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Landed_OnTheHero_HurtsAndCountsAsAFight()
    {
        BlowVoice voice = new(_stage.Audio, new ActorVoices(_stage.Audio), new BossVoice(_stage.Audio));
        StrikeImpactEvent hit = new(2, 1, Vector2.Zero, 5f, 50f, IsCritical: false, IsKilled: false, IsLocalAttacker: false, IsLocalVictim: true);

        bool fought = voice.Landed(in hit);

        fought.Should().BeTrue();
        _stage.Heard().Should().Equal("combat_player_hurt");
    }
}

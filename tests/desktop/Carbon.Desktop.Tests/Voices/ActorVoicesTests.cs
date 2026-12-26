// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Audio;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class ActorVoicesTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void Hit_AfterTheCreatureLeft_StillFindsItsFamily()
    {
        ActorVoices voices = new(_stage.Audio);
        RemoteEntityView slime = new(5, EntityKind.Monster, "slime", new Vector2(64f, 0f), Vector2.Zero, 8f, 30f, 100f, ArchetypeId: 101);
        voices.Look();
        voices.Observe(in slime);
        voices.Look();

        DefenderVoice defender = voices.Hit(5, slime.Position, killed: true);

        defender.Should().Be(DefenderVoice.Creature);
        _stage.Heard().Should().ContainSingle();
    }
}

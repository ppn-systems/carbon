// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Voices.Combat;
using Carbon.Desktop.Audio.Voices.World;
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

    [Theory]
    [InlineData(ActionAnimationKind.FlameBurst)]
    [InlineData(ActionAnimationKind.SpinSlash)]
    public void Observe_ASkillRightAfterASwing_IsHeardAsWell(ActionAnimationKind skill)
    {
        ActorVoices voices = new(_stage.Audio);
        RemoteEntityView idle = new(9, EntityKind.Player, "other", new Vector2(64f, 0f), Vector2.Zero, 8f, 100f, 100f);
        Frame(voices, idle);
        Frame(voices, idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = ActionAnimationKind.SwordSlash });
        int swing = _stage.Heard().Length;

        voices.Advance(0.15f);
        Frame(voices, idle with { AttackAnimRemaining = 0.42f, ActiveActionKind = skill });

        (swing, _stage.Heard().Length).Should().Be((1, 1));
    }

    [Fact]
    public void Observe_AnActMarkedSilent_IsNotHeard()
    {
        ActorVoices voices = new(_stage.Audio);
        RemoteEntityView idle = new(9, EntityKind.Player, "other", new Vector2(64f, 0f), Vector2.Zero, 8f, 100f, 100f);
        Frame(voices, idle);

        Frame(voices, idle with { AttackAnimRemaining = 0.3f, ActiveActionKind = ActionAnimationKind.SelfAura, SilentAct = true });

        _stage.Heard().Should().BeEmpty();
    }

    private static void Frame(ActorVoices voices, RemoteEntityView seen)
    {
        voices.Look();
        voices.Observe(in seen);
    }
}

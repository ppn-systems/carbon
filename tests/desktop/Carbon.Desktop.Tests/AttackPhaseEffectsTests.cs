// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Which effects a phase of an announced attack shows.</summary>
public sealed class AttackPhaseEffectsTests
{
    [Theory]
    [InlineData(MonsterRank.Elite, AttackKind.Spell, 2)]
    [InlineData(MonsterRank.Boss, AttackKind.Leap, 2)]
    [InlineData(MonsterRank.Normal, AttackKind.Spell, 0)]
    [InlineData(MonsterRank.Boss, AttackKind.Melee, 0)]
    public void Windup_OnlyAStrongCasterWarns(MonsterRank rank, AttackKind kind, int sheets)
    {
        using EntityAttackPhase phase = new()
        {
            NetworkId = 5UL,
            Phase = AttackPhase.Windup,
            AttackKind = kind,
            PhaseDurationTicks = 30,
            AreaRadius = 96f,
            TargetX = 50f,
        };

        List<WorldVfxEvent> effects = Effects(rank, phase);

        effects.Should().HaveCount(sheets);
        effects.Should().OnlyContain(e => e.CasterEntityId == 5UL && e.DurationOverrideSeconds == 1f);
    }

    [Theory]
    [InlineData(AttackKind.Spell, 50f)]
    [InlineData(AttackKind.Melee, 22f)]
    public void Active_ShowsItsEffectWhereTheAttackLands(AttackKind kind, float x)
    {
        using EntityAttackPhase phase = new()
        {
            NetworkId = 5UL,
            Phase = AttackPhase.Active,
            AttackKind = kind,
            TargetX = 50f,
            DirectionX = 1f,
            VisualVfxId = (byte)VfxClipId.StunnedStars,
        };

        Effects(MonsterRank.Normal, phase).Should().ContainSingle().Which.Position.Should().Be(new Vector2(x, 0f));
    }

    private static List<WorldVfxEvent> Effects(MonsterRank rank, EntityAttackPhase phase)
    {
        using EntitySpawn spawn = new() { NetworkId = 5UL, Kind = EntityKind.Monster, MonsterRank = (byte)rank };
        RemoteEntityState caster = RemoteEntityState.FromSpawn(spawn, nameKey: null);
        caster.ApplyAttackPhase(phase, tickRate: 30);
        List<WorldVfxEvent> effects = [];
        AttackPhaseEffects.Emit(effects, phase, caster, tickRate: 30);
        return effects;
    }
}

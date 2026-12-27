// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Testing;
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
        using EntityAttackPhaseEvent phase = new()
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
    [InlineData(VfxClipId.StunnedStars, 2)]
    [InlineData(VfxClipId.None, 0)]
    public void Windup_OfASlam_IsWarnedOfWhenItHasAStrikeSheet(VfxClipId sheet, int sheets)
    {
        using EntityAttackPhaseEvent phase = Slam(AttackPhase.Windup, sheet);

        List<WorldVfxEvent> effects = Effects(MonsterRank.Elite, phase);

        effects.Should().HaveCount(sheets);
    }

    [Fact]
    public void Active_OfASlam_ShowsItsSheetAtTheFeet()
    {
        using EntityAttackPhaseEvent phase = Slam(AttackPhase.Active, VfxClipId.StunnedStars);

        Effects(MonsterRank.Normal, phase).Should().ContainSingle().Which.Position.Should().Be(Vector2.Zero);
    }

    // The wire has no damage: the client tells a heavy slam by its strike sheet, so the data must keep the two together.
    [Fact]
    public void Every_heavy_slam_of_the_shipped_monsters_has_a_strike_sheet_and_no_light_one_does()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "monsters.json")));
        int slams = 0;
        foreach (JsonElement monster in doc.RootElement.GetProperty("monsters").EnumerateArray())
        {
            foreach (JsonElement attack in monster.GetProperty("attacks").EnumerateArray())
            {
                if (attack.GetProperty("kind").GetString() != "Melee" || !attack.TryGetProperty("halfAngleDegrees", out JsonElement half) || half.GetDouble() < 180)
                {
                    continue;
                }

                slams++;
                bool heavy = attack.TryGetProperty("damageMultiplier", out JsonElement multiplier) && multiplier.GetDouble() >= 1.3;
                attack.TryGetProperty("visualVfxId", out _).Should().Be(heavy, $"the slam of {monster.GetProperty("id").GetString()}");
            }
        }

        slams.Should().BeGreaterThan(5);
    }

    [Theory]
    [InlineData(AttackKind.Spell, 50f)]
    [InlineData(AttackKind.Melee, 22f)]
    public void Active_ShowsItsEffectWhereTheAttackLands(AttackKind kind, float x)
    {
        using EntityAttackPhaseEvent phase = new()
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

    private static EntityAttackPhaseEvent Slam(AttackPhase phase, VfxClipId sheet)
    {
        EntityAttackPhaseEvent packet = new()
        {
            NetworkId = 5UL,
            Phase = phase,
            AttackKind = AttackKind.Melee,
            Shape = AttackAreaShape.Cone,
            HalfAngleRadians = MathF.PI,
            PhaseDurationTicks = 30,
            AreaRadius = 64f,
            DirectionX = 1f,
            VisualVfxId = (byte)sheet,
        };
        return packet;
    }

    private static List<WorldVfxEvent> Effects(MonsterRank rank, EntityAttackPhaseEvent phase)
    {
        using EntityEnteredViewEvent spawn = new() { NetworkId = 5UL, Kind = EntityKind.Monster, MonsterRank = (byte)rank };
        RemoteEntityState caster = RemoteEntityState.FromSpawn(spawn, nameKey: null);
        caster.ApplyAttackPhase(phase, tickRate: 30);
        List<WorldVfxEvent> effects = [];
        AttackPhaseEffects.Emit(effects, phase, caster, tickRate: 30);
        return effects;
    }
}

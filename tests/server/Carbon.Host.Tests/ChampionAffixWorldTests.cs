// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using FluentAssertions;
using NSubstitute;
using Xunit;
using Carbon.Abstractions.World.Snapshots;

namespace Carbon.Host.Tests;

/// <summary>
/// Server-only champion affixes through the real world tick: every spawn carries one affix whose proc
/// marks the player on a landed hit (<c>AuthoritativeWorld.ApplyChampionAffixesOnHitLocked</c>).
/// </summary>
public sealed class ChampionAffixWorldTests
{
    private const int MaxTicks = 2_400;

    private static readonly StatusEffectCatalog s_marking = StatusEffectCatalog.LoadFromJson(
        """
        {
          "schemaVersion": 1,
          "effects": [ { "id": 1, "key": "marked", "icon": "status_poisoned", "durationSeconds": 600, "stacking": "Refresh", "maxLevel": 255, "persist": true } ],
          "monsterProcs": []
        }
        """);

    [Fact]
    public void MonsterHitsPlayer_WithAProcAffix_MarksThePlayer() =>
        Fight(withAffix: true).Should().BeTrue("the affix proc lands with every hit that has no proc of its own");

    [Fact]
    public void MonsterHitsPlayer_WithoutAffixes_DoesNotMarkThePlayer() =>
        Fight(withAffix: false).Should().BeFalse("no monster proc and no affix names the marked effect");

    private static bool Fight(bool withAffix)
    {
        CreatureContent creatures = CreatureContent.LoadDefault();
        MonsterRanksConfig ranks = creatures.Spawning.Ranks;
        ranks.Affixes = withAffix ? [new MonsterAffixConfig { Id = "marking", ProcEffectKey = "marked", ProcChance = 1f }] : [];
        foreach (MonsterRankTierConfig tier in ranks.Tiers)
        {
            // Every rank carries the affix here, so the test does not depend on which rank the nearby monster rolled.
            tier.AffixCount = withAffix ? 1 : 0;
        }

        ranks.Validate();

        AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink = new();
        AuthoritativeWorld world = new(
            1337UL,
            32f,
            0.0008f,
            30,
            Substitute.For<IChunkDeltaStore>(),
            Substitute.For<ICharacterStore>(),
            sink,
            new FixedTime(DateTimeOffset.FromUnixTimeSeconds(1_800_000_000L)),
            creatures: creatures,
            entropy: TestGameplayEntropy.Create(1UL),
            statusEffects: s_marking);
        _ = world.ApplyDebugOverrides(new WorldDebugOverrides { StartHour = 11f });
        EntitySpawnSnapshot mob = FindMonster(world, sink, creatures.Catalog);

        CharacterRecord victim = Character("Victim") with
        {
            Power = 40_000UL,
            CurrentHealth = 5_000f,
            MaxHealth = 5_000f,
            PositionX = mob.PositionX + 12f,
            PositionY = mob.PositionY,
        };
        EnterWorldOutcome entered = world.TryEnterWorld(900UL, victim);
        entered.Status.Should().Be(OpStatus.Ok);

        int hits = 0;
        for (int tick = 0; tick < MaxTicks && hits < 3; tick++)
        {
            world.StepFixedTick();
            hits = sink.CombatHits.Count(h => h.DefenderNetworkId == entered.PlayerNetworkId && h.Damage > 0f);
        }

        hits.Should().BeGreaterThan(0, "a player standing next to a monster is attacked");
        world.StepFixedTick();
        world.TryGetPendingCharacterSnapshot(victim.Id, out CharacterRecord? saved).Should().BeTrue();
        return saved!.StatusEffects.Contains("marked:", StringComparison.Ordinal);
    }

    private static EntitySpawnSnapshot FindMonster(AuthoritativeWorld world, AuthoritativeWorldMultiplayerTests.RecordingOutboundSink sink, MonsterCatalog catalog)
    {
        HashSet<ushort> affixeableArchetypes = [];
        foreach (MonsterDefinition def in catalog.Definitions)
        {
            if (def.Attacks.All(static a => a.ProcEffectKey is null))
            {
                _ = affixeableArchetypes.Add(def.ArchetypeId);
            }
        }

        for (int probeX = 1; probeX <= 40; probeX++)
        {
            ulong probeConn = 700UL + (ulong)probeX;
            world.TryEnterWorld(probeConn, Character($"Probe{probeX}") with
            {
                PositionX = ((probeX * 32) + 16) * 32f,
                PositionY = 16f * 32f,
            }).Status.Should().Be(OpStatus.Ok);
            world.StepFixedTick();
            EntitySpawnSnapshot? mob = sink.Spawns
                .Where(x => x.ConnectionId == probeConn && x.Snapshot.Kind == EntityKind.Monster && x.Snapshot.Level > 1 && affixeableArchetypes.Contains(x.Snapshot.ArchetypeId))
                .Select(x => (EntitySpawnSnapshot?)x.Snapshot)
                .FirstOrDefault();
            if (mob is not null)
            {
                return mob.Value;
            }
        }

        throw new InvalidOperationException("wilderness chunks away from the origin should populate monsters");
    }

    private static CharacterRecord Character(string name) =>
        new(Guid.NewGuid(), Guid.NewGuid(), name, 1, default, 0f, 0f, 100f, 100f, 0, [], DateTimeOffset.UnixEpoch);

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}

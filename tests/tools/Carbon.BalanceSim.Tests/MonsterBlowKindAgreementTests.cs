// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Maps.Props;
using Carbon.Primitives.Random;
using Carbon.Simulation.Clock;
using Carbon.Progression.Characters;
using Carbon.Progression.Races;
using Carbon.Simulation.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.BalanceSim.Tests;

/// <summary>The report mitigates a monster's blow as the game does (ADR-021 D4, prompt 327).</summary>
public sealed class MonsterBlowKindAgreementTests
{
    [Fact]
    public void The_simulation_and_the_server_agree_on_every_attack_of_every_monster()
    {
        BalanceContent content = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        CharacterProgressionService server = Server(content);
        CombatModel simulation = new(content);
        // Armour and magic resistance far apart: the two kinds cannot be mistaken for each other.
        DerivedCharacterStats stats = new(1_000f, 100f, 100f, Defense: 0f, 1f, 1f, MagicResist: 500f);
        List<string> differences = [];
        int compared = 0;

        foreach (MonsterDefinition def in content.Creatures.Catalog.Definitions)
        {
            ScaledMonsterStats monster = simulation.Monster(def, Math.Max(1, def.MinLevel), isNight: false, MonsterRank.Normal);
            (float Multiplier, byte Rank)[] shipped = [.. def.Attacks.Select(a => (a.DamageMultiplier, a.RequiredRank))];
            for (int i = 0; i < shipped.Length; i++)
            {
                if (shipped[i].Multiplier <= 0f)
                {
                    continue;
                }

                // This attack alone deals damage; the others stay, so the monster is the caster it was.
                for (int other = 0; other < shipped.Length; other++)
                {
                    def.Attacks[other].DamageMultiplier = other == i ? shipped[other].Multiplier : 0f;
                }

                AttackProfileDefinition attack = def.Attacks[i];
                DamageKind kind = server.ResolveMonsterDamageKind(def.ArchetypeId, attack.Kind);
                uint swingTicks = attack.WindupTicks + attack.TravelTicks + attack.ActiveTicks + attack.RecoveryTicks;
                double cycle = Math.Max(0.1d, Math.Max(attack.CooldownTicks, swingTicks) / (double)FixedTickClock.WorldTickRate);
                double hit = content.Progression.Mitigation.Mitigate(monster.Damage * attack.DamageMultiplier, kind, in stats, monster.Level);
                double expected = hit / cycle * (1d - content.Progression.Mitigation.GetEvasionChance(in stats, monster.Level));

                double told = simulation.IncomingDamagePerSecond(def, in monster, (MonsterRank)byte.MaxValue, in stats);
                compared++;
                if (Math.Abs(told - expected) > expected * 1e-4)
                {
                    differences.Add($"{def.Id} {attack.Kind}: the game deals {kind}");
                }

                for (int other = 0; other < shipped.Length; other++)
                {
                    def.Attacks[other].DamageMultiplier = shipped[other].Multiplier;
                }
            }
        }

        compared.Should().BeGreaterThan(20);
        differences.Should().BeEmpty();
    }

    private static CharacterProgressionService Server(BalanceContent content) => new(
        new WorldSimulation(),
        content.Progression,
        content.Creatures.Catalog,
        new WorldTables(
            content.Economy.ItemRules, content.Economy, content.Skills, RaceCatalog.LoadShippedDefaults(), PropHarvestTable.LoadEmbedded()),
        new WorldTickClock(),
        static _ => { },
        static _ => { },
        new GameplayEntropy(GameplayKey.FromBytes([.. Enumerable.Repeat((byte)1, GameplayKey.SizeInBytes)]), 0UL, 30, GameplayEntropy.DefaultEpochSeconds));
}

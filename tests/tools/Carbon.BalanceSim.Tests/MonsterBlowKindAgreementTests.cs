// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Time;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Primitives.Random;
using Carbon.Progression.Characters;
using Carbon.Progression.Races;
using Carbon.Simulation.Clock;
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
        IncomingDamage server = Server(content);
        CombatModel simulation = new(content);
        // Armour and magic resistance far apart: the two kinds cannot be mistaken for each other.
        DerivedCharacterStats stats = new(1_000f, 100f, 100f, Defense: 0f, 1f, 1f, MagicResist: 500f);
        List<string> differences = [];
        int compared = 0;

        foreach (MonsterDefinition def in content.Creatures.Catalog.Definitions)
        {
            ScaledMonsterStats monster = simulation.Monster(def, Math.Max(1, def.MinLevel), isNight: false, MonsterRank.Normal);
            // The simulation tells the average over the monster's attacks, each by the kind the server strikes with.
            List<double> expected = [];
            List<string> kinds = [];
            foreach (AttackProfileDefinition attack in def.Attacks.Where(a => a.DamageMultiplier > 0f))
            {
                DamageKind kind = server.KindOfMonsterBlow(def.ArchetypeId, attack.Kind);
                uint swingTicks = attack.WindupTicks + attack.TravelTicks + attack.ActiveTicks + attack.RecoveryTicks;
                double cycle = Math.Max(0.1d, Math.Max(attack.CooldownTicks, swingTicks) / (double)FixedTickClock.WorldTickRate);
                double hit = content.Progression.Mitigation.Mitigate(monster.Damage * attack.DamageMultiplier, kind, in stats, monster.Level);
                expected.Add(hit / cycle * (1d - content.Progression.Mitigation.GetEvasionChance(in stats, monster.Level)));
                kinds.Add($"{attack.Kind} {kind}");
            }

            if (expected.Count == 0)
            {
                continue;
            }

            double told = simulation.IncomingDamagePerSecond(def, in monster, (MonsterRank)byte.MaxValue, in stats);
            compared += expected.Count;
            if (Math.Abs(told - expected.Average()) > expected.Average() * 1e-4)
            {
                differences.Add($"{def.Id}: the game deals {string.Join(", ", kinds)}");
            }
        }

        compared.Should().BeGreaterThan(20);
        differences.Should().BeEmpty();
    }

    private static IncomingDamage Server(BalanceContent content)
    {
        WorldSimulation simulation = new();
        WorldTables tables = new(
            content.Economy.ItemRules, content.Economy, content.Skills, RaceCatalog.LoadShippedDefaults(), PropHarvestTable.LoadEmbedded(),
            PropRegrowthRules.LoadEmbedded());
        return new IncomingDamage(
            simulation,
            new DerivedStats(simulation, content.Progression, tables),
            content.Creatures.Catalog,
            new WorldTickClock(),
            new GameplayEntropy(GameplayKey.FromBytes([.. Enumerable.Repeat((byte)1, GameplayKey.SizeInBytes)]), 0UL, 30, GameplayEntropy.DefaultEpochSeconds));
    }
}

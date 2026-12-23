// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Contracts.Entities;
using Carbon.Items.Enhancement;
using Carbon.Progression.Characters;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.BalanceSim.Tests;

/// <summary>ADR-087 D4: in the simulation a set bonus raises no tier's kill speed or survivability by more than 5 % (two exceptions, carbon#340).</summary>
public sealed class ArmourSetBalanceTests(ITestOutputHelper output)
{
    [Fact]
    public void Simulate_EveryTierKit_SetBonusStaysWithinFivePercent()
    {
        string bare = Directory.CreateTempSubdirectory("carbon-nosets").FullName;
        try
        {
            foreach (string file in Directory.GetFiles(RepositoryPaths.ConfigDirectory, "*.json"))
            {
                File.Copy(file, Path.Combine(bare, Path.GetFileName(file)));
            }

            File.WriteAllText(Path.Combine(bare, "item_sets.json"), """{"version":1,"sets":[]}""");
            BalanceContent with = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
            BalanceContent without = BalanceContent.LoadFromDirectory(bare);
            BalanceProfile profile = BalanceProfile.Fast;
            GearLadder ladder = new(with.Economy.Items, profile.TargetLevel, with.Economy.ItemRules.ItemSets);
            List<string> over = [];
            foreach (byte forge in new byte[] { 0, ItemEnhancementPolicy.MaxUpgradeLevel })
            {
                for (int tier = 1; tier <= ladder.TierCount; tier++)
                {
                    int level = Math.Max(1, ladder.RequiredLevel[tier]);
                    (double killWith, double lifeWith) = Measure(with, profile, ladder, tier, level, forge);
                    (double killWithout, double lifeWithout) = Measure(without, profile, ladder, tier, level, forge);
                    double kill = (killWithout / killWith) - 1d;
                    double life = (lifeWith / lifeWithout) - 1d;
                    string row = string.Create(CultureInfo.InvariantCulture, $"tier {tier} +{forge}: kill time {killWithout:0.00}s -> {killWith:0.00}s ({kill:+0.0%;-0.0%}), survival {lifeWithout:0.0}s -> {lifeWith:0.0}s ({life:+0.0%;-0.0%})");
                    output.WriteLine(row);
                    // Iron's survival and Stormscale's kill speed exceed D4 with D2's own values: an owner decision
                    // (carbon#340). Remove the exception with it; every other number is held to D4.
                    double killCeiling = tier == 6 ? 0.07d : 0.05d;
                    double lifeCeiling = tier == 2 ? 0.07d : 0.05d;
                    if (kill > killCeiling || life > lifeCeiling)
                    {
                        over.Add(row);
                    }
                }
            }

            over.Should().BeEmpty("ADR-087 D4");
        }
        finally
        {
            Directory.Delete(bare, recursive: true);
        }
    }

    // Mean kill and survival time of the tier's kit against every land monster at the tier's stage.
    private static (double Kill, double Life) Measure(BalanceContent content, BalanceProfile profile, GearLadder ladder, int tier, int level, byte forge)
    {
        CombatModel combat = new(content, profile);
        CharacterLoadout hero = new BuildSearch(content, profile, combat, ladder).Dress(tier, level, forge, enchant: false);
        DerivedCharacterStats stats = combat.Stats(hero);
        double kill = 0d;
        double life = 0d;
        int count = 0;
        foreach (MonsterDefinition def in content.Creatures.Catalog.Definitions.ToArray().Where(d => d.Attacks.Any(a => a.DamageMultiplier > 0f && a.RequiredRank == 0)))
        {
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
            kill += combat.TimeToKill(hero, in stats, def, in monster);
            life += combat.TimeToDie(def, in monster, MonsterRank.Normal, in stats);
            count++;
        }

        return (kill / count, life / count);
    }
}

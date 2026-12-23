// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Items.Sockets;
using Carbon.Progression.Characters;
using Carbon.Testing;
using FluentAssertions;
using Xunit;
using Xunit.Abstractions;

namespace Carbon.BalanceSim.Tests;

/// <summary>
/// ADR-093 D5: with every socket filled by a level III gem, chosen for the most gain, no tier kills or survives more than
/// 8 % better in the simulation (values: ADR-100).
/// </summary>
public sealed class GemBalanceTests(ITestOutputHelper output)
{
    private const double Limit = 0.08d;

    [Fact]
    public void Simulate_EveryTierKit_FullLevelThreeGemsStayWithinEightPercent()
    {
        BalanceContent content = BalanceContent.LoadFromDirectory(RepositoryPaths.ConfigDirectory);
        BalanceProfile profile = BalanceProfile.Fast;
        GearLadder ladder = new(content.Economy.Items, profile.TargetLevel, content.Economy.ItemRules.ItemSets);
        List<string> over = [];
        int socketed = 0;
        foreach (byte forge in new byte[] { 0, ItemEnhancementPolicy.MaxUpgradeLevel })
        {
            for (int tier = 1; tier <= ladder.TierCount; tier++)
            {
                int level = Math.Max(1, ladder.RequiredLevel[tier]);
                CombatModel combat = new(content, profile);
                CharacterLoadout hero = new BuildSearch(content, profile, combat, ladder).Dress(tier, level, forge, enchant: false);
                List<(int Slot, int Socket)> sockets = Sockets(content, hero);
                if (sockets.Count == 0)
                {
                    continue;
                }

                socketed++;
                (double killBare, double lifeBare) = Measure(content, combat, hero, level);
                Fill(hero, sockets, []);
                double kill = Best(content, combat, hero, sockets, level, m => -m.Kill, out (double Kill, double Life) fastest) ? (killBare / fastest.Kill) - 1d : 0d;
                Fill(hero, sockets, []);
                double life = Best(content, combat, hero, sockets, level, m => m.Life, out (double Kill, double Life) toughest) ? (toughest.Life / lifeBare) - 1d : 0d;
                string row = string.Create(CultureInfo.InvariantCulture, $"tier {tier} +{forge}, {sockets.Count} sockets: kill speed {kill:+0.0%;-0.0%}, survival {life:+0.0%;-0.0%}");
                output.WriteLine(row);
                if (kill > Limit || life > Limit)
                {
                    over.Add(row);
                }
            }
        }

        socketed.Should().BeGreaterThan(0, "the ladder reaches tiers with sockets");
        over.Should().BeEmpty("ADR-093 D5");
    }

    private static List<(int Slot, int Socket)> Sockets(BalanceContent content, CharacterLoadout hero)
    {
        List<(int Slot, int Socket)> sockets = [];
        foreach (int slot in CharacterLoadout.ArmorSlots.Prepend(CharacterLoadout.WeaponSlot))
        {
            ItemSlot item = hero.Equipment.GetSlot(slot);
            for (int i = 0; !item.IsEmpty && i < content.Economy.ItemRules.Gems.GetSocketCount(item.ItemId); i++)
            {
                sockets.Add((slot, i));
            }
        }

        return sockets;
    }

    private static void Fill(CharacterLoadout hero, List<(int Slot, int Socket)> sockets, IReadOnlyList<Gem> gems)
    {
        for (int i = 0; i < sockets.Count; i++)
        {
            (int slot, int socket) = sockets[i];
            ItemSlot item = hero.Equipment.GetSlot(slot);
            hero.Equipment.SetSlot(slot, item with { Sockets = item.Sockets.With(socket, i < gems.Count ? gems[i] : default) });
        }
    }

    // Greedy choice of one level III gem per socket, twice over, keeping whatever scores highest.
    private static bool Best(
        BalanceContent content,
        CombatModel combat,
        CharacterLoadout hero,
        List<(int Slot, int Socket)> sockets,
        int level,
        Func<(double Kill, double Life), double> score,
        out (double Kill, double Life) best)
    {
        Gem[] chosen = new Gem[sockets.Count];
        best = Measure(content, combat, hero, level);
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < sockets.Count; i++)
            {
                double top = double.NegativeInfinity;
                Gem pick = default;
                for (int kind = 0; kind < Gem.Kinds; kind++)
                {
                    chosen[i] = Gem.Of((GemKind)kind, Gem.Levels);
                    Fill(hero, sockets, chosen);
                    (double Kill, double Life) measured = Measure(content, combat, hero, level);
                    if (score(measured) > top)
                    {
                        (top, pick, best) = (score(measured), chosen[i], measured);
                    }
                }

                chosen[i] = pick;
                Fill(hero, sockets, chosen);
            }
        }

        return true;
    }

    // Mean kill and survival time of the kit against every land monster at the tier's stage.
    private static (double Kill, double Life) Measure(BalanceContent content, CombatModel combat, CharacterLoadout hero, int level)
    {
        DerivedCharacterStats stats = combat.Stats(hero);
        double kill = 0d;
        double life = 0d;
        int count = 0;
        foreach (MonsterDefinition def in content.Creatures.Catalog.Definitions.ToArray().Where(d => d.Attacks.Any(a => a.DamageMultiplier > 0f && a.RequiredRank == 0)))
        {
            ScaledMonsterStats monster = combat.Monster(def, level, isNight: false, MonsterRank.Normal);
            double incoming = combat.IncomingDamagePerSecond(def, in monster, MonsterRank.Normal, in stats);
            kill += combat.TimeToKill(hero, in stats, def, in monster);
            life += stats.MaxHealth / Math.Max(1e-6, incoming);
            count++;
        }

        return (kill / count, life / count);
    }
}

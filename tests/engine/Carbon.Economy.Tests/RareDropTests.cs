// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Carbon.Economy.Loot;
using Carbon.Economy.Rules;
using Carbon.Items.Definitions;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>The rare drops of a harsh world (ADR-202 D3), measured among the entries a kill of one level can drop.</summary>
public sealed class RareDropTests
{
    private static readonly int[] s_levels = [1, 20, 50, 100];
    private static readonly Lazy<LootCatalog> s_harsh = new(Harsh);

    [Fact]
    public void Harsh_EveryShippedTable_RaisesTheShareOfEveryLevelByAQuarter()
    {
        int raised = 0;
        foreach (LootTable usual in ShippedConfig.Loot.All)
        {
            LootTable harsh = Table(s_harsh.Value, usual.Id);
            foreach (int level in s_levels)
            {
                (long chances, long of) = new WeightedLootPool(harsh, level).RareOdds;
                double share = Share(usual, level);

                (of == 0L ? 0d : (double)chances / of).Should().BeApproximately(Math.Min(1d, share * 1.25), 1e-12, $"of {usual.Id} at level {level}");
                raised += share is > 0d and < 0.8 ? 1 : 0;
            }
        }

        raised.Should().BeGreaterThan(20, "the shipped tables have rare entries to raise");
    }

    [Theory]
    [InlineData(20)]
    [InlineData(50)]
    public void Harsh_Picks_FallOnRareEntriesAsOftenAsTheOddsSay(int level)
    {
        LootTable table = s_harsh.Value.All.ToArray().First(t => new WeightedLootPool(t, level).RareOdds is { Chances: > 0 } odds && odds.Chances * 4 < odds.Of * 3);
        WeightedLootPool pool = new(table, level);
        (long chances, long of) = pool.RareOdds;
        DeterministicRandom random = LootRoller.CreateRandom(TestGameplayKeys.Key(7), tick: 1UL, sourceId: 1UL);
        const int Picks = 1_000_000;
        int rare = 0;

        for (int i = 0; i < Picks; i++)
        {
            int picked = pool.Pick(ref random);
            if (picked >= 0 && table.Weighted[picked].Rare)
            {
                table.Weighted[picked].AllowsLevel(level).Should().BeTrue();
                rare++;
            }
        }

        ((double)rare / Picks).Should().BeApproximately((double)chances / of, 0.002);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(400_000_000)]
    public void Raised_ATableOfRareEntriesAlone_AlwaysDropsOne(int weight)
    {
        LootTable table = Compile(125, (weight, true), (weight, true));
        WeightedLootPool pool = new(table, 1);
        DeterministicRandom random = LootRoller.CreateRandom(TestGameplayKeys.Key(7), tick: 1UL, sourceId: 2UL);

        pool.RareOdds.Chances.Should().Be(pool.RareOdds.Of);
        for (int i = 0; i < 1_000; i++)
        {
            pool.Pick(ref random).Should().BeInRange(0, 1);
        }
    }

    [Fact]
    public void Raised_LargeWeights_KeepTheirShare()
    {
        (long chances, long of) = new WeightedLootPool(Compile(125, (400_000_000, true), (1_200_000_000, false)), 1).RareOdds;

        ((double)chances / of).Should().BeApproximately(0.3125, 1e-12);
    }

    [Fact]
    public void Raised_Roll_AllocatesNothing()
    {
        LootTable demon = Table(s_harsh.Value, "demon");
        LootPityState pity = default;
        LootContext context = new(80, PlayerLevel: 80, IsElite: true);
        DeterministicRandom random = LootRoller.CreateRandom(TestGameplayKeys.Key(1), tick: 1UL, sourceId: 1UL);

        AllocationResult window = AllocationProbe.Measure(10_000, warmupIterations: 10_000, kill =>
        {
            Span<LootDrop> drops = stackalloc LootDrop[16];
            _ = LootRoller.Roll(demon, context, ref random, ref pity, drops);
        });

        window.Bytes.Should().Be(0, $"the roll path is on the kill hot path ({window})");
    }

    [Fact]
    public void UsualShare_TheMarksChangeNoRoll()
    {
        WeightedLootPool marked = new(Compile(100, (3, true), (5, false)), 1);
        WeightedLootPool plain = new(Compile(100, (3, false), (5, false)), 1);
        DeterministicRandom first = LootRoller.CreateRandom(TestGameplayKeys.Key(7), tick: 1UL, sourceId: 3UL);
        DeterministicRandom second = LootRoller.CreateRandom(TestGameplayKeys.Key(7), tick: 1UL, sourceId: 3UL);

        for (int i = 0; i < 1_000; i++)
        {
            marked.Pick(ref first).Should().Be(plain.Pick(ref second));
        }
    }

    [Fact]
    public void Harsh_TheSignaturePieceIsAQuarterLikelier()
    {
        foreach (LootTable usual in ShippedConfig.Loot.All)
        {
            Table(s_harsh.Value, usual.Id).SignatureChancePpm
                .Should().Be((int)Math.Round(usual.SignatureChancePpm * 1.25, MidpointRounding.AwayFromZero));
        }
    }

    private static double Share(LootTable table, int level)
    {
        HashSet<uint> rare = [.. ShippedConfig.Items.All.ToArray().Where(static item => item.Rarity >= ItemRarity.Rare).Select(static item => item.Id)];
        List<LootEntry> allowed = [.. table.Weighted.ToArray().Where(entry => entry.AllowsLevel(level))];
        double total = table.NothingWeight + allowed.Sum(static entry => (double)entry.Weight);
        return total == 0d ? 0d : allowed.Where(entry => rare.Contains(entry.ItemId)).Sum(static entry => (double)entry.Weight) / total;
    }

    private static LootCatalog Harsh()
    {
        Dictionary<string, byte[]> documents = new(StringComparer.Ordinal)
        {
            ["items"] = Encoding.UTF8.GetBytes(ShippedConfig.Read("items.json")),
            ["loot"] = Encoding.UTF8.GetBytes(ShippedConfig.Read("loot.json")),
        };
        RuledDocuments.Apply(new WorldRules { Difficulty = Difficulty.Harsh }, documents);
        return LootCatalog.LoadFromJson(Encoding.UTF8.GetString(documents["loot"]), ShippedConfig.Items, ShippedConfig.Economy);
    }

    private static LootTable Table(LootCatalog catalog, string id) =>
        catalog.TryGet(id, out LootTable? table) ? table : throw new InvalidDataException(id);

    private static LootTable Compile(int percent, params (int Weight, bool Rare)[] entries)
    {
        LootTableDefinition table = new()
        {
            Id = "test",
            Entries = [.. entries.Select(static e => new LootEntryDefinition { Item = "gnoll_hide", Weight = e.Weight, Rare = e.Rare })],
        };
        return LootCatalog.Compile([table], ShippedConfig.Items, ShippedConfig.Economy, percent).All[0];
    }
}

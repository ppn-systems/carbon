// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Economy.Enhancement;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// A series of forge attempts (ADR-197): the same rolls and prices as single attempts, ended at the first of a level
/// won, a broken item, an attempt that cannot be paid and the count.
/// </summary>
public sealed class ForgeSeriesTests
{
    private const int TargetSlot = 0;
    private const ulong Tick = 40UL;
    private const ulong Owner = 9001UL;
    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(Path.Combine(AppContext.BaseDirectory, "config"));
    private static ItemRules Rules => s_economy.ItemRules;

    private static uint Ward => s_economy.Items.ResolveId("forge_ward_scroll");

    private static uint Blessed => s_economy.Items.ResolveId("blessed_forge_scroll");

    [Theory]
    [InlineData((byte)3, 0U, 10)]
    [InlineData((byte)6, 0U, 100)]
    [InlineData((byte)6, 1U, 100)]
    [InlineData((byte)9, 0U, 100)]
    [InlineData((byte)9, 2U, 100)]
    public void Run_IsTheSameAsSingleAttemptsWithTheSameRollsStoppedByTheRule(byte level, uint scrollKind, int count)
    {
        uint scroll = scrollKind == 0U ? 0U : scrollKind == 1U ? Ward : Blessed;
        for (ulong secret = 1; secret <= 60; secret++)
        {
            Kit series = new(level);
            Kit singles = new(level);
            (ForgeSeriesReport report, OpStatus status, ulong nonce) = series.Run(scroll, count, secret);

            int made = 0;
            ulong single = 0UL;
            long gold = 0L;
            uint experience = 0U;
            EnhancementOutcome last = EnhancementOutcome.None;
            while (made < count)
            {
                ItemSlot target = singles.Bag.GetSlot(TargetSlot);
                uint picked = Applies(scroll, in target) ? scroll : 0U;
                DeterministicRandom random = ForgeEnhancer.CreateRandom(TestGameplayKeys.Key(secret), Tick, Owner, ++single);
                ForgeAttempt attempt = ForgeEnhancer.TryEnhance(Rules, singles.Wallet, singles.Bag, TargetSlot, picked, ref random, Tick);
                if (attempt.Status != OpStatus.Ok)
                {
                    single--;
                    break;
                }

                made++;
                gold += attempt.GoldSpent;
                last = attempt.Outcome;
                experience += attempt.Outcome == EnhancementOutcome.Success ? ForgeEnhancer.ExperienceFor(attempt.NewLevel) : 0U;
                if (attempt.IsDestroyed || attempt.Outcome == EnhancementOutcome.Success)
                {
                    break;
                }
            }

            status.Should().Be(OpStatus.Ok);
            report.Attempts.Should().Be(made);
            report.LastOutcome.Should().Be(last);
            report.GoldSpent.Should().Be(gold);
            report.Experience.Should().Be(experience);
            nonce.Should().Be(single, "each attempt takes a roll stream of its own");
            series.Wallet.Gold.Should().Be(singles.Wallet.Gold);
            series.Bag.Slots.ToArray().Should().Equal(singles.Bag.Slots.ToArray());
        }
    }

    [Fact]
    public void Run_ALevelWonOnTheFirstAttempt_EndsThere()
    {
        Kit kit = new(level: 0);

        (ForgeSeriesReport report, OpStatus status, _) = kit.Run(0U, 100, secret: 1);

        status.Should().Be(OpStatus.Ok);
        report.Stop.Should().Be(SeriesStop.Reached, "+0 always succeeds");
        report.Attempts.Should().Be(1);
        report.LevelAfter.Should().Be(1);
    }

    [Theory]
    [InlineData((byte)6, SeriesStop.Reached, 1)]
    [InlineData((byte)6, SeriesStop.Reached, 3)]
    [InlineData((byte)9, SeriesStop.Broken, 1)]
    [InlineData((byte)9, SeriesStop.Broken, 3)]
    public void Run_EndsAtTheAttemptThatDecidesIt_AlsoTheFirstAndTheLastAsked(byte level, SeriesStop stop, int attempts)
    {
        const int Count = 3;
        ForgeSeriesReport report = Find(level, 0U, Count, r => r.Stop == stop && r.Attempts == attempts);

        report.LevelBefore.Should().Be(level);
        report.LevelAfter.Should().Be(stop == SeriesStop.Broken ? (byte)0 : (byte)(level + 1));
        report.ItemId.Should().Be(StarterGameCatalog.IronSword, "a broken item is still named");
    }

    [Fact]
    public void Run_ADroppedLevelWonBack_EndsTheSeries()
    {
        ForgeSeriesReport report = Find(6, 0U, 100, r => r.Stop == SeriesStop.Reached && r.LevelAfter == r.LevelBefore);

        report.Attempts.Should().BeGreaterThan(1, "a drop alone does not end it");
        report.LastPreviousLevel.Should().Be(5);
        report.Net.Should().Be(EnhancementOutcome.Success, "a level rose");
        report.Experience.Should().Be(ForgeEnhancer.ExperienceFor(6));
    }

    [Fact]
    public void Run_ADropAlone_DoesNotEndTheSeries()
    {
        ForgeSeriesReport report = Find(6, 0U, 2, r => r.Stop == SeriesStop.CountUsed && r.LevelAfter < r.LevelBefore);

        report.Attempts.Should().Be(2);
        report.Net.Should().Be(EnhancementOutcome.Downgrade);
    }

    [Fact]
    public void Run_AllAttemptsUsedWithoutALevel_SaysTheCountWasUsed()
    {
        ForgeSeriesReport report = Find(9, Blessed, 3, r => r.Stop == SeriesStop.CountUsed);

        report.Attempts.Should().Be(3);
        report.LevelAfter.Should().Be(9);
        report.ScrollsSpent.Should().Be(3);
    }

    [Theory]
    [InlineData(SeriesStop.ShortOfGold)]
    [InlineData(SeriesStop.ShortOfMaterial)]
    [InlineData(SeriesStop.ShortOfProtection)]
    public void Run_TheNextAttemptCannotBePaid_EndsAfterWhatWasPaid(SeriesStop stop)
    {
        for (ulong secret = 1; secret <= 200; secret++)
        {
            Kit kit = new(level: 9);
            kit.Leave(stop, attempts: 2);
            (ForgeSeriesReport report, OpStatus status, _) = kit.Run(Blessed, 10, secret);
            if (report.Stop == SeriesStop.Reached)
            {
                continue;
            }

            status.Should().Be(OpStatus.Ok);
            report.Stop.Should().Be(stop);
            report.Attempts.Should().Be(2);
            return;
        }

        Assert.Fail("no secret failed both attempts");
    }

    [Theory]
    [InlineData(SeriesStop.ShortOfGold)]
    [InlineData(SeriesStop.ShortOfMaterial)]
    [InlineData(SeriesStop.ShortOfProtection)]
    public void Run_PaidForExactlyTheCount_SaysTheCountWasUsed(SeriesStop scarce)
    {
        ForgeSeriesReport report = new();
        for (ulong secret = 1; secret <= 200 && report.Stop != SeriesStop.CountUsed; secret++)
        {
            Kit kit = new(level: 9);
            kit.Leave(scarce, attempts: 2);
            (report, _, _) = kit.Run(Blessed, 2, secret);
        }

        report.Stop.Should().Be(SeriesStop.CountUsed);
        report.Attempts.Should().Be(2);
    }

    [Theory]
    [InlineData(SeriesStop.ShortOfGold)]
    [InlineData(SeriesStop.ShortOfMaterial)]
    [InlineData(SeriesStop.ShortOfProtection)]
    public void Run_TheFirstAttemptCannotBePaid_RefusesAndSpendsNothing(SeriesStop scarce)
    {
        Kit kit = new(level: 9);
        kit.Leave(scarce, attempts: 0);
        ItemSlot[] bag = kit.Bag.Slots.ToArray();
        long gold = kit.Wallet.Gold;

        (ForgeSeriesReport report, OpStatus status, ulong nonce) = kit.Run(Blessed, 100, secret: 1);

        status.Should().Be(OpStatus.Conflict);
        report.Attempts.Should().Be(0);
        nonce.Should().Be(0UL);
        kit.Wallet.Gold.Should().Be(gold);
        kit.Bag.Slots.ToArray().Should().Equal(bag);
    }

    [Fact]
    public void Run_ThePickedScrollCannotApplyToTheFirstAttempt_IsInvalid()
    {
        Kit kit = new(level: 2);

        (ForgeSeriesReport report, OpStatus status, _) = kit.Run(Blessed, 10, secret: 1);

        status.Should().Be(OpStatus.Invalid);
        report.Attempts.Should().Be(0);
    }

    [Fact]
    public void Run_AfterADropWhereThePickedScrollHasNothingToKeep_AttemptsWithoutSpendingIt()
    {
        // The shipped scrolls all keep the level, so the rule is shown on a table with a scroll that only keeps the item.
        using TempConfig config = new("\"item\": \"forge_ward_scroll\", \"preventsDowngrade\": true, \"preventsDestroy\": false",
            "\"item\": \"forge_ward_scroll\", \"preventsDowngrade\": false, \"preventsDestroy\": true");
        uint guard = config.Economy.Items.ResolveId("forge_ward_scroll");
        for (ulong secret = 1; secret <= 500; secret++)
        {
            Kit kit = new(level: 8, config.Economy);
            int held = kit.Bag.CountItem(guard);
            (ForgeSeriesReport report, _, _) = kit.Run(guard, 20, secret);
            if (report.Attempts > report.ScrollsSpent)
            {
                (held - kit.Bag.CountItem(guard)).Should().Be(report.ScrollsSpent);
                report.ScrollsSpent.Should().BeGreaterThan(0);
                return;
            }
        }

        Assert.Fail("no secret dropped the item below +8");
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    public void Run_AnOrderWithNoAttemptOrNoSlot_IsInvalid(int count, int slotOffset)
    {
        Kit kit = new(level: 6);
        int slot = count == 0 ? TargetSlot : kit.Bag.Capacity + slotOffset;
        ForgeSeriesReport report = new();
        ulong nonce = 0UL;

        ForgeSeries.Run(
            Rules,
            new Holdings(kit.Wallet, kit.Bag),
            new ForgeSeriesOrder(slot, 0U, count),
            TestGameplayKeys.Key(1UL),
            new SeriesActor(OwnerId: Owner, Tick: Tick),
            ref nonce,
            report)
            .Should().Be(OpStatus.Invalid);
        report.Attempts.Should().Be(0);
    }

    [Fact]
    public void Run_ReusingAReport_ForgetsTheSeriesBefore()
    {
        ForgeSeriesReport report = new();
        ulong nonce = 0UL;
        for (int run = 0; run < 2; run++)
        {
            Kit kit = new(level: 0);
            _ = ForgeSeries.Run(
                Rules,
                new Holdings(kit.Wallet, kit.Bag),
                new ForgeSeriesOrder(TargetSlot, 0U, 5),
                TestGameplayKeys.Key(1UL),
                new SeriesActor(OwnerId: Owner, Tick: Tick),
                ref nonce,
                report);
        }

        report.Attempts.Should().Be(1);
        report.Materials.ToArray().Should().OnlyContain(m => m.Quantity == 1);
    }

    [Theory]
    [InlineData(SeriesStop.Broken, (byte)9, (byte)0, EnhancementOutcome.Destroyed)]
    [InlineData(SeriesStop.Reached, (byte)6, (byte)7, EnhancementOutcome.Success)]
    [InlineData(SeriesStop.Reached, (byte)6, (byte)6, EnhancementOutcome.Success)]
    [InlineData(SeriesStop.Reached, (byte)8, (byte)7, EnhancementOutcome.Success)]
    [InlineData(SeriesStop.CountUsed, (byte)6, (byte)5, EnhancementOutcome.Downgrade)]
    [InlineData(SeriesStop.ShortOfGold, (byte)6, (byte)6, EnhancementOutcome.NoChange)]
    public void NetOutcome_IsWhatTheSeriesAsAWholeDid(SeriesStop stop, byte before, byte after, EnhancementOutcome expected) =>
        ForgeSeries.NetOutcome(stop, before, after).Should().Be(expected);

    [Theory]
    [InlineData(SeriesStop.ShortOfGold)]
    [InlineData(SeriesStop.ShortOfMaterial)]
    [InlineData(SeriesStop.ShortOfProtection)]
    public void CountPayable_IsWhatTheScarcestCostAllows(SeriesStop scarce)
    {
        Kit kit = new(level: 9);
        kit.Leave(scarce, attempts: 7);
        ItemSlot target = kit.Bag.GetSlot(TargetSlot);
        _ = ItemEnhancementRules.TryGetStep(Rules, in target, out EnhancementStep? step);

        ForgeSeries.CountPayable(kit.Bag.Slots, step!, Blessed, kit.Wallet.Gold).Should().Be(7);
    }

    private static bool Applies(uint scroll, in ItemSlot target) =>
        scroll != 0U &&
        ItemEnhancementRules.TryGetStep(Rules, in target, out EnhancementStep? row) &&
        Rules.Enhancement.TryGetProtection(scroll, out EnhancementProtection protection) &&
        protection.AppliesTo(row);

    private static ForgeSeriesReport Find(byte level, uint scroll, int count, Func<ForgeSeriesReport, bool> wanted)
    {
        for (ulong secret = 1; secret <= 4000; secret++)
        {
            (ForgeSeriesReport report, _, _) = new Kit(level).Run(scroll, count, secret);
            if (wanted(report))
            {
                return report;
            }
        }

        throw new InvalidOperationException("no secret gives the series looked for");
    }

    // An iron sword, plenty of everything it costs, plenty of both scrolls and a full purse.
    private sealed class Kit
    {
        private readonly GameEconomy _economy;

        public Kit(byte level, GameEconomy? economy = null)
        {
            _economy = economy ?? s_economy;
            this.Bag = new InventoryContainer(PlayerInventoryLayout.TotalCapacity);
            this.Bag.SetSlot(TargetSlot, new ItemSlot(StarterGameCatalog.IronSword, 1, Durability: 100f, UpgradeLevel: level));
            int slot = 1;
            foreach (string id in (string[])["iron_ingot", "stone_core", "mana_crystal", "forge_ward_scroll", "blessed_forge_scroll"])
            {
                uint item = _economy.Items.ResolveId(id);
                this.Bag.SetSlot(slot++, new ItemSlot(item, Math.Min(99, _economy.Items.GetMaxStack(item))));
            }

            this.Wallet = new Wallet(1UL);
            _ = this.Wallet.TryCredit(CurrencyKind.Gold, 100_000_000L, CurrencyReason.Quest, 0UL);
        }

        public InventoryContainer Bag { get; }

        public Wallet Wallet { get; }

        // Leaves exactly `attempts` attempts' worth of one cost in the purse or the bag.
        public void Leave(SeriesStop cost, int attempts)
        {
            ItemSlot target = this.Bag.GetSlot(TargetSlot);
            _ = ItemEnhancementRules.TryGetStep(_economy.ItemRules, in target, out EnhancementStep? step);
            if (cost == SeriesStop.ShortOfGold)
            {
                _ = this.Wallet.TrySpend(CurrencyKind.Gold, this.Wallet.Gold - (step!.Gold * attempts), CurrencyReason.Quest, 0UL);
            }
            else if (cost == SeriesStop.ShortOfMaterial)
            {
                uint item = step!.Materials[0].ItemId;
                _ = this.Bag.TryRemove(item, this.Bag.CountItem(item) - (step.Materials[0].Quantity * attempts));
            }
            else
            {
                uint blessed = _economy.Items.ResolveId("blessed_forge_scroll");
                _ = this.Bag.TryRemove(blessed, this.Bag.CountItem(blessed) - attempts);
            }
        }

        public (ForgeSeriesReport Report, OpStatus Status, ulong Nonce) Run(uint scroll, int count, ulong secret)
        {
            ForgeSeriesReport report = new();
            ulong nonce = 0UL;
            OpStatus status = ForgeSeries.Run(
                _economy.ItemRules,
                new Holdings(this.Wallet, this.Bag),
                new ForgeSeriesOrder(TargetSlot, scroll, count),
                TestGameplayKeys.Key(secret),
                new SeriesActor(OwnerId: Owner, Tick: Tick),
                ref nonce,
                report);
            return (report, status, nonce);
        }
    }

    private sealed class TempConfig : IDisposable
    {
        private readonly string _root = Directory.CreateTempSubdirectory("carbon-series-").FullName;

        public TempConfig(string from, string to)
        {
            string source = Path.Combine(AppContext.BaseDirectory, "config");
            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string target = Path.Combine(_root, Path.GetRelativePath(source, file));
                _ = Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }

            string table = Path.Combine(_root, "enhancement.json");
            File.WriteAllText(table, File.ReadAllText(table).Replace(from, to, StringComparison.Ordinal));
            this.Economy = GameEconomy.LoadFromDirectory(_root);
        }

        public GameEconomy Economy { get; }

        public void Dispose() => Directory.Delete(_root, recursive: true);
    }
}

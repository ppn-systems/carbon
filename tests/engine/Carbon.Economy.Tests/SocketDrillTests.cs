// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Forge;
using Carbon.Economy.Currency;
using Carbon.Economy.Gems.Drilling;
using Carbon.Economy.Series;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Sockets;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// Drilling a socket (ADR-197 D5 to D8): sockets open one after another for gold and a bit, a miss takes only the cost,
/// and a series is the same as single attempts, ended when the socket opens, when the next attempt cannot be paid or at
/// the count.
/// </summary>
public sealed class SocketDrillTests
{
    private const int Slot = 0;
    private const int BitSlot = 1;
    private const ulong Tick = 40UL;
    private const ulong Owner = 9001UL;
    private const long Purse = 10_000_000L;

    private static ItemRules Rules => GemKit.Economy.ItemRules;

    private static uint Bit => Rules.Gems.Drill.BitItemId;

    // A tier 5 piece: two sockets.
    private static ItemSlot Saber => GemKit.Fresh("emberite_saber");

    [Fact]
    public void TheShippedNumbers_AreAHalfAndAFifth_WithGoldByTier()
    {
        DrillRules drill = Rules.Gems.Drill;

        drill.BitItemId.Should().Be(GemKit.Id("socket_drill"));
        drill.ChanceOf(0).Should().Be(0.5f);
        drill.ChanceOf(1).Should().Be(0.2f);
        new[] { drill.GoldOf(3), drill.GoldOf(4), drill.GoldOf(5), drill.GoldOf(6) }.Should().Equal(250L, 1_100L, 3_700L, 7_500L);
    }

    [Fact]
    public void TryDrill_TakesTheGoldAndOneBit_AndOpensTheNextSocketOrNothing()
    {
        bool sawHit = false, sawMiss = false;
        for (ulong secret = 1; secret <= 40 && !(sawHit && sawMiss); secret++)
        {
            InventoryContainer bag = Kit(Saber, bits: 3);
            Wallet wallet = GemKit.Wallet(Purse);
            DeterministicRandom random = SocketDrill.CreateRandom(TestGameplayKeys.Key(secret), Tick, Owner, 1UL);

            DrillAttempt attempt = SocketDrill.TryDrill(Rules, wallet, bag, Slot, ref random, Tick);

            attempt.Status.Should().Be(OpStatus.Ok);
            attempt.GoldSpent.Should().Be(3_700L);
            wallet.Gold.Should().Be(Purse - 3_700L);
            bag.GetSlot(BitSlot).Quantity.Should().Be(2);
            bag.GetSlot(Slot).Should().Be(attempt.Opened ? Saber with { Sockets = default(ItemSockets).DrillNext() } : Saber);
            sawHit |= attempt.Opened;
            sawMiss |= !attempt.Opened;
        }

        (sawHit && sawMiss).Should().BeTrue();
    }

    [Theory]
    [InlineData(0, 0.5)]
    [InlineData(1, 0.2)]
    public void TryDrill_OpensAsOftenAsItsChanceSays(int drilled, double chance)
    {
        ItemSlot piece = Saber;
        for (int i = 0; i < drilled; i++)
        {
            piece = piece with { Sockets = piece.Sockets.DrillNext() };
        }

        const int Trials = 4_000;
        int hits = 0;
        for (ulong n = 1; n <= Trials; n++)
        {
            InventoryContainer bag = Kit(piece, bits: 1);
            DeterministicRandom random = SocketDrill.CreateRandom(TestGameplayKeys.Key(7UL), Tick, Owner, n);
            hits += SocketDrill.TryDrill(Rules, GemKit.Wallet(Purse), bag, Slot, ref random, Tick).Opened ? 1 : 0;
        }

        (hits / (double)Trials).Should().BeApproximately(chance, 0.025);
    }

    [Fact]
    public void TryDrill_AMiss_HarmsNeitherTheLevelNorTheGems()
    {
        ItemSlot piece = GemKit.Gear("emberite_saber") with
        {
            Sockets = default(ItemSockets).With(0, Gem.Of(GemKind.Ruby, 2)),
            UpgradeLevel = 7,
        };
        for (ulong n = 1; n <= 30; n++)
        {
            InventoryContainer bag = Kit(piece, bits: 1);
            DeterministicRandom random = SocketDrill.CreateRandom(TestGameplayKeys.Key(3UL), Tick, Owner, n);

            DrillAttempt attempt = SocketDrill.TryDrill(Rules, GemKit.Wallet(Purse), bag, Slot, ref random, Tick);

            bag.GetSlot(Slot).Should().Be(attempt.Opened ? piece with { Sockets = piece.Sockets.DrillNext() } : piece);
        }
    }

    [Theory]
    [InlineData("a piece of a tier without sockets", OpStatus.Invalid)]
    [InlineData("a piece with every socket drilled", OpStatus.Invalid)]
    [InlineData("an empty slot", OpStatus.Invalid)]
    [InlineData("a slot past the bag", OpStatus.Invalid)]
    [InlineData("no bit", OpStatus.Conflict)]
    [InlineData("one gold short", OpStatus.Conflict)]
    public void Run_WhenTheFirstAttemptCannotRun_SpendsNothing(string refusal, OpStatus expected)
    {
        (InventoryContainer bag, long gold, int slot) = refusal switch
        {
            "a piece of a tier without sockets" => (Kit(GemKit.Fresh("wood_sword"), bits: 3), Purse, Slot),
            "a piece with every socket drilled" => (Kit(GemKit.Gear("emberite_saber"), bits: 3), Purse, Slot),
            "an empty slot" => (Kit(Saber, bits: 3), Purse, 5),
            "a slot past the bag" => (Kit(Saber, bits: 3), Purse, 900),
            "no bit" => (Kit(Saber, bits: 0), Purse, Slot),
            _ => (Kit(Saber, bits: 3), 3_699L, Slot),
        };
        ItemSlot[] before = bag.Slots.ToArray();
        Wallet wallet = GemKit.Wallet(gold);

        (OpStatus status, DrillSeriesReport report, ulong nonce) = Run(bag, wallet, slot, 10, secret: 1UL);

        status.Should().Be(expected);
        report.Attempts.Should().Be(0);
        nonce.Should().Be(0UL);
        bag.Slots.ToArray().Should().Equal(before);
        wallet.Gold.Should().Be(gold);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void Run_IsTheSameAsSingleAttemptsWithTheSameRollsStoppedWhenTheSocketOpens(int count)
    {
        for (ulong secret = 1; secret <= 80; secret++)
        {
            InventoryContainer series = Kit(Saber with { Sockets = default(ItemSockets).DrillNext() }, bits: 12);
            InventoryContainer singles = Kit(series.GetSlot(Slot), bits: 12);
            Wallet seriesWallet = GemKit.Wallet(30_000L);
            Wallet singlesWallet = GemKit.Wallet(30_000L);

            (OpStatus status, DrillSeriesReport report, ulong nonce) = Run(series, seriesWallet, Slot, count, secret);

            int made = 0;
            bool opened = false;
            while (made < count && !opened)
            {
                DeterministicRandom random = SocketDrill.CreateRandom(TestGameplayKeys.Key(secret), Tick, Owner, (ulong)(made + 1));
                DrillAttempt attempt = SocketDrill.TryDrill(Rules, singlesWallet, singles, Slot, ref random, Tick);
                if (attempt.Status != OpStatus.Ok)
                {
                    break;
                }

                made++;
                opened = attempt.Opened;
            }

            status.Should().Be(OpStatus.Ok);
            report.Attempts.Should().Be(made);
            report.Opened.Should().Be(opened);
            report.Socket.Should().Be(1);
            report.GoldSpent.Should().Be(made * 3_700L);
            nonce.Should().Be((ulong)made, "each attempt takes a roll stream of its own");
            seriesWallet.Gold.Should().Be(singlesWallet.Gold);
            series.Slots.ToArray().Should().Equal(singles.Slots.ToArray());
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void Run_StopsForEachReason_AlsoOnTheFirstAndTheLastAttempt(int attempts)
    {
        ulong miss = SecretThatMisses(attempts);

        // The count is used up.
        Run(Kit(Saber, bits: 10), GemKit.Wallet(Purse), Slot, attempts, miss).Report.Stop.Should().Be(SeriesStop.CountUsed);

        // The bits run out with the last attempt asked for still to come.
        (_, DrillSeriesReport bits, _) = Run(Kit(Saber, bits: attempts), GemKit.Wallet(Purse), Slot, attempts + 1, miss);
        (bits.Stop, bits.Attempts).Should().Be((SeriesStop.ShortOfMaterial, attempts));

        // The gold runs out the same way.
        (_, DrillSeriesReport gold, _) = Run(Kit(Saber, bits: 10), GemKit.Wallet(3_700L * attempts), Slot, attempts + 1, miss);
        (gold.Stop, gold.Attempts).Should().Be((SeriesStop.ShortOfGold, attempts));

        // The socket opens, also on the attempt that would have been the last.
        ulong hit = SecretThatHitsAt(attempts);
        InventoryContainer bag = Kit(Saber, bits: 10);
        (_, DrillSeriesReport opened, _) = Run(bag, GemKit.Wallet(Purse), Slot, attempts, hit);
        (opened.Stop, opened.Attempts, opened.Opened).Should().Be((SeriesStop.Reached, attempts, true));
        bag.GetSlot(Slot).Sockets.Drilled.Should().Be(1);
        Run(Kit(Saber, bits: 10), GemKit.Wallet(Purse), Slot, 100, hit).Report.Attempts
            .Should().Be(attempts, "the next socket takes a press of its own");
    }

    private static InventoryContainer Kit(ItemSlot piece, int bits) =>
        bits > 0 ? GemKit.Bag((Slot, piece), (BitSlot, new ItemSlot(Bit, bits))) : GemKit.Bag((Slot, piece));

    private static (OpStatus Status, DrillSeriesReport Report, ulong Nonce) Run(
        InventoryContainer bag, Wallet wallet, int slot, int count, ulong secret)
    {
        DrillSeriesReport report = new();
        ulong nonce = 0UL;
        DrillSeriesOrder order = new(slot, count);
        OpStatus status = DrillSeries.Run(
            Rules,
            new Holdings(wallet, bag),
            in order,
            TestGameplayKeys.Key(secret),
            new SeriesActor(OwnerId: Owner, Tick: Tick),
            ref nonce,
            report);
        return (status, report, nonce);
    }

    private static bool Opens(ulong secret, int attempt) =>
        SocketDrill.CreateRandom(TestGameplayKeys.Key(secret), Tick, Owner, (ulong)attempt).NextBool(Rules.Gems.Drill.ChanceOf(0));

    private static ulong SecretThatMisses(int attempts) => Search(secret =>
    {
        for (int i = 1; i <= attempts; i++)
        {
            if (Opens(secret, i))
            {
                return false;
            }
        }

        return true;
    });

    private static ulong SecretThatHitsAt(int attempt) => Search(secret =>
    {
        for (int i = 1; i < attempt; i++)
        {
            if (Opens(secret, i))
            {
                return false;
            }
        }

        return Opens(secret, attempt);
    });

    private static ulong Search(Func<ulong, bool> matches)
    {
        for (ulong secret = 1; secret < 10_000UL; secret++)
        {
            if (matches(secret))
            {
                return secret;
            }
        }

        throw new InvalidOperationException("No secret gives that run of rolls.");
    }
}

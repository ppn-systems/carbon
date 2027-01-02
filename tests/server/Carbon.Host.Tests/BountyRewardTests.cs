// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Application.Bounties;
using Carbon.Contracts.Adventures.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Notices;
using Carbon.Economy;
using Carbon.Economy.Bounties;
using Carbon.Economy.Currency;
using Carbon.Primitives.Random;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What a claimed contract pays (ADR-224): gold always, the rest by a roll of its own.</summary>
public sealed class BountyRewardTests
{
    private const ushort Ticket = 369;

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public async Task GoldOfARank_IsCappedTheSame_OnTheBoardAndInTheWallet(int slot)
    {
        using BountyBoardFixture board = new(economy: s_economy);
        board.Hero.Power = board.World.Progression.StagePower.GetStagePowerThreshold(6);
        long cap = s_economy.Config.Bounty.GetGoldCap(6, slot);

        WorldBountyOutcome offered = await board.ActAsync(WorldAsks.Bounty.Query);
        offered.Entries[slot].RewardGold.Should().Be((int)Math.Min(BountyTierCatalog.ForSlot(slot).MaxGold, cap));

        await CompleteAsync(board, (byte)slot);
        long before = board.Hero.Wallet.Gold;
        (await board.ActAsync(WorldAsks.Bounty.Claim, (byte)slot)).Status.Should().Be(OpStatus.Ok);

        (board.Hero.Wallet.Gold - before).Should().Be(cap, "every rank rolls above the cap of a stage 6 hero");
    }

    [Fact]
    public async Task AContractThatRolledEverything_PaysItAllInOneClaim_AtStageOne_AndNamesIt()
    {
        ManualClock clock = new();
        (BountyBoardFixture board, BountyContractTemplate contract) = Find(
            static c => c.RewardDiamonds > 0 && c.RewardItemCount > 0 && c.TrainingTrimMinutes > 0, clock);
        using BountyBoardFixture _ = board;
        long finish = Train(board, clock, TimeSpan.FromHours(10));
        await CompleteAsync(board, 0);
        Wallet wallet = board.Hero.Wallet;
        (long gold, long diamonds) = (wallet.Gold, wallet.Diamonds);

        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Ok);
        board.Step();

        long paid = Math.Min(contract.RewardGold, s_economy.Config.Bounty.GetGoldCap(1, 0));
        (wallet.Gold - gold, wallet.Diamonds - diamonds).Should().Be((paid, contract.RewardDiamonds));
        Tickets(board).Should().Be(contract.RewardItemCount);
        board.Hero.Progression.TrainingFinishUtcMs.Should().Be(finish - (contract.TrainingTrimMinutes * 60_000L));
        Line(board).Should().Equal(
            Number(paid), Number(contract.RewardDiamonds), Number(contract.RewardItemCount), Number(contract.TrainingTrimMinutes));
    }

    [Fact]
    public async Task ATrainingShorterThanTheLesson_Ends()
    {
        ManualClock clock = new();
        (BountyBoardFixture board, _) = Find(static c => c.TrainingTrimMinutes > 0, clock);
        using BountyBoardFixture owned = board;
        _ = Train(board, clock, TimeSpan.FromMinutes(1));
        await CompleteAsync(board, 0);

        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Ok);
        board.Step();

        board.Hero.Progression.IsTrainingSkill.Should().BeFalse();
        board.Hero.Progression.GetSkillRank(1).Should().Be(1, "a training that ends by a bounty gives its rank");
        Line(board)[3].Should().Be("done");
    }

    [Fact]
    public async Task WithoutASkillInTraining_NothingOfTheLessonIsPaidOrKept()
    {
        ManualClock clock = new();
        (BountyBoardFixture board, _) = Find(static c => c.TrainingTrimMinutes > 0, clock);
        using BountyBoardFixture owned = board;
        await CompleteAsync(board, 0);

        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Ok);
        board.Step();

        board.Hero.Progression.IsTrainingSkill.Should().BeFalse();
        Line(board)[3].Should().Be("0");
        long finish = Train(board, clock, TimeSpan.FromHours(10));
        board.Step();
        board.Hero.Progression.TrainingFinishUtcMs.Should().Be(finish);
    }

    [Fact]
    public async Task AFullWallet_RefusesTheWholeClaim_AndNothingIsShortened()
    {
        ManualClock clock = new();
        (BountyBoardFixture board, _) = Find(static c => c.TrainingTrimMinutes > 0 && c.RewardItemCount > 0, clock);
        using BountyBoardFixture owned = board;
        long finish = Train(board, clock, TimeSpan.FromHours(10));
        await CompleteAsync(board, 0);
        Wallet wallet = board.Hero.Wallet;
        wallet.Restore(wallet.GoldCap, wallet.Diamonds, wallet.Sequence);

        (await board.ActAsync(WorldAsks.Bounty.Claim, 0)).Status.Should().Be(OpStatus.Conflict);

        board.Hero.Progression.TrainingFinishUtcMs.Should().Be(finish);
        Tickets(board).Should().Be(0);
    }

    [Fact]
    public void TheRolls_AreIndependent_AndTheSameAfterARestart()
    {
        GameplayKey key = GameplayKey.FromBytes([1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16]);
        BountyService before = new(TestGameplayEntropy.Create(1UL), key);
        BountyService after = new(TestGameplayEntropy.Create(2UL), key);
        BountyContractTemplate[] dealt = new BountyContractTemplate[BountyDay.SlotCount];
        BountyContractTemplate[] again = new BountyContractTemplate[BountyDay.SlotCount];
        int[] outcomes = new int[8];
        for (int hero = 1; hero <= 4000; hero++)
        {
            Guid id = new(hero, 0, 0, new byte[8]);
            before.FillCharacterContracts(id, 1, 1, stamp: 7, dealt);
            after.FillCharacterContracts(id, 1, 1, stamp: 7, again);

            again.Should().Equal(dealt, "a stored board keeps its stamp over a restart");
            BountyContractTemplate c = dealt[7];
            outcomes[(c.RewardDiamonds > 0 ? 1 : 0) | (c.RewardItemCount > 0 ? 2 : 0) | (c.TrainingTrimMinutes > 0 ? 4 : 0)]++;
        }

        // Mythic: diamonds 27 %, tickets 25 %, training 60 %. Each combination is close to the product of its chances.
        double[] chances = [0.27, 0.25, 0.60];
        for (int combination = 0; combination < outcomes.Length; combination++)
        {
            double expected = 1d;
            for (int roll = 0; roll < chances.Length; roll++)
            {
                expected *= (combination & (1 << roll)) != 0 ? chances[roll] : 1d - chances[roll];
            }

            (outcomes[combination] / 4000d).Should().BeApproximately(expected, 0.025, "combination {0}", combination);
        }
    }

    // The first hero whose first contract of slot 0 rolled what is asked for.
    private static (BountyBoardFixture Board, BountyContractTemplate Contract) Find(
        Func<BountyContractTemplate, bool> wanted, TimeProvider clock)
    {
        using BountyBoardFixture probe = new(economy: s_economy);
        for (int hero = 1; hero <= 10_000; hero++)
        {
            Guid id = new(hero, 0, 0, new byte[8]);
            BountyContractTemplate contract = probe.Service.GetCharacterContracts(id, 1)[0];
            if (wanted(contract))
            {
                return (new BountyBoardFixture(economy: s_economy, heroId: id, time: clock), contract);
            }
        }

        throw new InvalidOperationException("No hero rolls that.");
    }

    private static long Train(BountyBoardFixture board, TimeProvider clock, TimeSpan left)
    {
        long finish = clock.GetUtcNow().Add(left).ToUnixTimeMilliseconds();
        board.Hero.Progression.SetTraining(skillId: 1, targetRank: 1, finish);
        return finish;
    }

    private static async Task CompleteAsync(BountyBoardFixture board, byte slot)
    {
        BountyContractEntry accepted = (await board.ActAsync(WorldAsks.Bounty.Accept, slot).ConfigureAwait(true)).Entries[slot];
        for (int i = 0; i < accepted.RequiredCount; i++)
        {
            board.Kill(accepted.TargetId);
        }
    }

    private static int Tickets(BountyBoardFixture board) =>
        board.Hero.Inventory.Slots.ToArray().Where(s => s.ItemId == Ticket).Sum(s => s.Quantity);

    private static string[] Line(BountyBoardFixture board) =>
        board.Sink.SystemNotices.Should().ContainSingle(n => n.Kind == SystemNoticeKind.BountyClaimed).Subject.Args;

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}

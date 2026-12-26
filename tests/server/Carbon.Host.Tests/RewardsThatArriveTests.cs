// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.Bounties;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Contracts.Social;
using Carbon.Economy;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;
using Hero = Carbon.Host.Tests.RiftWorldFixture.Hero;

namespace Carbon.Host.Tests;

/// <summary>Money of a reward is never dropped: what is asked for is refused, what comes by itself waits (ADR-120).</summary>
public sealed class RewardsThatArriveTests
{
    private const byte Slots = 8;

    private static readonly GameEconomy s_economy = GameEconomy.LoadFromDirectory(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!);

    [Theory]
    [InlineData(CurrencyKind.Gold)]
    [InlineData(CurrencyKind.Diamond)]
    public async Task BountyClaim_WithNoRoomForTheMoney_IsRefusedAndPaysAfterSpending(CurrencyKind currency)
    {
        (BountyBoardFixture board, byte slot, BountyContractTemplate contract) = await ReadyContractAsync(currency).ConfigureAwait(true);
        long amount = currency == CurrencyKind.Gold
            ? Math.Min(contract.RewardGold, s_economy.Config.Bounty.GetGoldCap(1))
            : contract.RewardDiamonds;
        Wallet wallet = board.Hero.Wallet;
        OneShortOfTheCap(wallet, currency);
        long gold = wallet.Gold;
        long diamonds = wallet.Diamonds;
        ItemSlot[] bag = board.Hero.Inventory.Slots.ToArray();

        WorldBountyOutcome refused = await board.ActAsync(BountyActionKind.Claim, slot);

        refused.Status.Should().Be(OpStatus.Conflict);
        refused.Entries[slot].State.Should().Be(BountySlotState.Completed, "the contract is kept");
        (wallet.Gold, wallet.Diamonds).Should().Be((gold, diamonds));
        board.Hero.Inventory.Slots.ToArray().Should().Equal(bag, "no material is taken");
        board.Step();
        WalletFullNotices(board.Sink).Should().ContainSingle()
            .Which.Should().Equal(currency == CurrencyKind.Gold ? "gold" : "diamond", amount.ToString(System.Globalization.CultureInfo.InvariantCulture));

        wallet.Restore(0L, 0L, wallet.Sequence);
        (await board.ActAsync(BountyActionKind.Claim, slot)).Status.Should().Be(OpStatus.Ok);

        wallet.GetBalance(currency).Should().Be(amount);
    }

    [Fact]
    public void QuestTurnIn_WithNoRoomForTheGold_KeepsTheQuestOpenAndPaysLater()
    {
        QuestWorldFixture f = new(quest: QuestWorldFixture.QuestAt("first_wood", progress: 8L));
        Wallet wallet = f.Hero.Wallet;
        OneShortOfTheCap(wallet, CurrencyKind.Gold);
        long gold = wallet.Gold;
        ItemSlot[] bag = f.Hero.Inventory.Slots.ToArray();

        f.World.TryTurnInQuest(QuestWorldFixture.Conn, 0UL).Should().Be(OpStatus.Conflict);
        f.Step(1);

        f.Quest.Should().Be(QuestWorldFixture.QuestAt("first_wood", progress: 8L));
        wallet.Gold.Should().Be(gold);
        f.Hero.Inventory.Slots.ToArray().Should().Equal(bag);
        WalletFullNotices(f.Sink).Should().ContainSingle().Which.Should().Equal("gold", "15");

        wallet.Restore(0L, 0L, wallet.Sequence);
        f.World.TryTurnInQuest(QuestWorldFixture.Conn, 0UL).Should().Be(OpStatus.Ok);

        wallet.Gold.Should().Be(15L);
    }

    [Fact]
    public async Task RiftClear_WithNoRoomForTheGold_PaysTheShardsAtOnceAndTheGoldAfterSpending()
    {
        using RiftWorldFixture f = new();
        Hero[] party = f.Party("An", "Binh");
        await f.StartAsync(party);
        Wallet wallet = f.State(party[0]).Wallet;
        OneShortOfTheCap(wallet, CurrencyKind.Gold);
        long full = wallet.Gold;

        f.Win();

        RiftStatusSnapshot ended = f.Statuses(party[0]).Last(s => s.EndReason == RiftEndReason.Completed);
        ended.Gold.Should().Be(0, "it is not in the wallet yet");
        ended.Shards.Should().BePositive();
        f.State(party[0]).Wallet.Gold.Should().Be(full);
        long due = f.Statuses(party[1]).Last(s => s.EndReason == RiftEndReason.Completed).Gold;
        due.Should().BePositive();
        (await f.Store.LoadAsync(party[0].Record.Id)).Taken.Should().Be(1, "the day's reward is used");

        f.StepSeconds(3);
        WalletFullNotices(f.Sink).Should().ContainSingle("told once, not every tick")
            .Which.Should().Equal("gold", due.ToString(System.Globalization.CultureInfo.InvariantCulture));

        f.State(party[0]).Wallet.Restore(0L, 0L, 0UL);
        f.StepSeconds(3);

        f.State(party[0]).Wallet.Gold.Should().Be(due, "paid once");
    }

    [Fact]
    public void WorldBossClaim_WithNoRoomForTheGold_StaysAndIsRolledAndPaidOnce()
    {
        WorldBossFixture f = new();
        f.Raise();
        Wallet wallet = f.Player(1UL).Wallet;
        OneShortOfTheCap(wallet, CurrencyKind.Gold);
        long full = wallet.Gold;
        ItemSlot[] bag = f.Player(1UL).Inventory.Slots.ToArray();
        f.World.LandBlowOnWorldBoss(1UL, f.BossMaxHealth);

        f.Step(5 * WorldBossFixture.TickRate);

        f.World.Shared.BossClaims.Claims.Should().ContainSingle();
        wallet.Gold.Should().Be(full);
        f.Player(1UL).Inventory.Slots.ToArray().Should().Equal(bag, "nothing is rolled yet");
        WalletFullNotices(f.Sink).Should().ContainSingle("told once, not every tick").Which[0].Should().Be("gold");

        f.World.LeaveWorld(1UL);
        f.Enter(1UL);
        Wallet back = f.Player(1UL).Wallet;
        OneShortOfTheCap(back, CurrencyKind.Gold);
        f.Step(3 * WorldBossFixture.TickRate);
        f.World.Shared.BossClaims.Claims.Should().ContainSingle();
        WalletFullNotices(f.Sink).Should().ContainSingle("also after coming back");

        back.Restore(0L, 0L, back.Sequence);
        f.Step(3 * WorldBossFixture.TickRate);

        f.World.Shared.BossClaims.Claims.Should().BeEmpty();
        long paid = back.Gold;
        paid.Should().BePositive();
        ItemSlot[] rolled = f.Player(1UL).Inventory.Slots.ToArray();
        f.Step(3 * WorldBossFixture.TickRate);
        back.Gold.Should().Be(paid);
        f.Player(1UL).Inventory.Slots.ToArray().Should().Equal(rolled);
    }

    [Theory]
    [InlineData(CurrencyKind.Gold, "gold")]
    [InlineData(CurrencyKind.Diamond, "diamond")]
    public async Task ClaimedContract_IsNamedByWhatItPaid(CurrencyKind currency, string named)
    {
        (BountyBoardFixture board, byte slot, BountyContractTemplate contract) = await ReadyContractAsync(currency).ConfigureAwait(true);

        (await board.ActAsync(BountyActionKind.Claim, slot).ConfigureAwait(true)).Status.Should().Be(OpStatus.Ok);
        board.Step();

        long amount = currency == CurrencyKind.Gold ? Math.Min(contract.RewardGold, board.Hero.Wallet.Gold) : contract.RewardDiamonds;
        board.Sink.SystemNotices.Where(n => n.Kind == SystemNoticeKind.BountyClaimed).Select(n => n.Args).Should()
            .ContainSingle().Which.Should().Equal(named, amount.ToString(CultureInfo.InvariantCulture));
    }

    private static void OneShortOfTheCap(Wallet wallet, CurrencyKind currency) =>
        wallet.Restore(
            currency == CurrencyKind.Gold ? wallet.GoldCap - 1L : wallet.Gold,
            currency == CurrencyKind.Diamond ? wallet.DiamondCap - 1L : wallet.Diamonds,
            wallet.Sequence);

    private static string[][] WalletFullNotices(RecordingOutboundSink sink) =>
        [.. sink.SystemNotices.Where(n => n.Kind == SystemNoticeKind.WalletFull).Select(n => n.Args)];

    // A hero whose first accepted contract pays this currency, with its goal met.
    private static async Task<(BountyBoardFixture Board, byte Slot, BountyContractTemplate Contract)> ReadyContractAsync(CurrencyKind currency)
    {
        for (int seed = 1; seed < 200; seed++)
        {
            BountyBoardFixture board = new(economy: s_economy, heroId: new Guid(seed, 0, 0, new byte[8]));
            BountyContractTemplate[] contracts = board.Service.GetCharacterContracts(board.HeroId, 1, turnNumber: 1);
            for (byte slot = 0; slot < Slots; slot++)
            {
                BountyContractTemplate contract = contracts[slot];
                // At most 1 diamond under the cap has no room for two.
                if ((currency == CurrencyKind.Gold ? contract.RewardGold : contract.RewardDiamonds) < 2)
                {
                    continue;
                }

                WorldBountyOutcome accepted = await board.ActAsync(BountyActionKind.Accept, slot).ConfigureAwait(true);
                accepted.Status.Should().Be(OpStatus.Ok);
                accepted.DayNumber.Should().Be(1);
                if (contract.ObjectiveKind == BountyObjectiveKind.DeliverMaterial)
                {
                    board.Hero.Inventory.SetSlot(5, new ItemSlot(contract.TargetId, contract.RequiredCount));
                }
                else
                {
                    for (int i = 0; i < contract.RequiredCount; i++)
                    {
                        board.Kill(contract.TargetId);
                    }
                }

                return (board, slot, contract);
            }
        }

        throw new InvalidOperationException($"no contract paying {currency} was rolled");
    }
}

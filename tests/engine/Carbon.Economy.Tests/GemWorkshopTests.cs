// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Linq;
using Carbon.Economy.Currency;
using Carbon.Economy.Gems;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>
/// The forge socket actions (ADR-093, ADR-099): items and gold are conserved on success, and every refusal changes
/// nothing. The forge and bag lock checks live in the world and are tested in the host tests.
/// </summary>
public sealed class GemWorkshopTests
{
    private const long Purse = 100_000L;

    private static readonly Gem s_ruby = Gem.Of(GemKind.Ruby, 1);

    private static uint Ruby => GemKit.GemId(GemKind.Ruby, 1);

    private static uint Rough => GemKit.Economy.ItemRules.Gems.RoughGemItemId;

    [Fact]
    public void Insert_MovesOneGemIntoTheSocketAndChargesTheTierFee()
    {
        InventoryContainer bag = GemKit.Bag((0, GemKit.Gear("emberite_saber")), (1, new ItemSlot(Ruby, 2)));
        Wallet wallet = GemKit.Wallet(Purse);

        SocketAttempt attempt = Apply(wallet, bag, SocketAction.Insert, 0, 1, 1);

        attempt.Should().Be(new SocketAttempt(SocketError.None, GoldSpent: 250L));
        bag.GetSlot(0).Should().Be(GemKit.Gear("emberite_saber", default, s_ruby));
        bag.GetSlot(1).Should().Be(new ItemSlot(Ruby, 1));
        wallet.Gold.Should().Be(Purse - 250L);
    }

    [Fact]
    public void Remove_ReturnsTheGemAndChargesFourTimesTheFee()
    {
        InventoryContainer bag = GemKit.Bag((0, GemKit.Gear("emberite_saber", s_ruby)), (1, new ItemSlot(Ruby, 2)));
        Wallet wallet = GemKit.Wallet(Purse);

        SocketAttempt attempt = Apply(wallet, bag, SocketAction.Remove, 0);

        attempt.Should().Be(new SocketAttempt(SocketError.None, Ruby, 1_000L));
        bag.GetSlot(0).Should().Be(GemKit.Gear("emberite_saber"));
        bag.GetSlot(1).Should().Be(new ItemSlot(Ruby, 3));
        wallet.Gold.Should().Be(Purse - 1_000L);
    }

    [Fact]
    public void Cut_TurnsOneRoughGemIntoTwoLevelOneGems_ForFree()
    {
        for (ulong seed = 1; seed <= 40; seed++)
        {
            InventoryContainer bag = GemKit.Bag((0, new ItemSlot(Rough, 3)));
            Wallet wallet = GemKit.Wallet(Purse);
            DeterministicRandom random = new(seed);

            SocketAttempt attempt = GemWorkshop.TryApply(
                GemKit.Economy.ItemRules, wallet, bag, new SocketOrder(SocketAction.Cut, SlotIndex: 0), ref random);

            attempt.IsOk.Should().BeTrue();
            attempt.CutItems.Should().HaveCount(2).And.OnlyContain(item => GemKit.Economy.ItemRules.Gems.GemOf(item).Level == 1);
            attempt.ResultItemId.Should().Be(attempt.CutItems[0]);
            bag.CountItem(Rough).Should().Be(2);
            attempt.CutItems.Distinct().Sum(bag.CountItem).Should().Be(2);
            wallet.Gold.Should().Be(Purse);
        }
    }

    [Fact]
    public void Cut_RollsEachGemForItself_AndEveryKindComesUp()
    {
        HashSet<GemKind> kinds = [];
        int pairs = 0;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            InventoryContainer bag = GemKit.Bag((0, new ItemSlot(Rough, 1)));
            DeterministicRandom random = new(seed);
            SocketAttempt attempt = GemWorkshop.TryApply(
                GemKit.Economy.ItemRules, GemKit.Wallet(0L), bag, new SocketOrder(SocketAction.Cut, SlotIndex: 0), ref random);
            kinds.UnionWith(attempt.CutItems.Select(item => GemKit.Economy.ItemRules.Gems.GemOf(item).Kind));
            pairs += attempt.CutItems[0] == attempt.CutItems[1] ? 0 : 1;
        }

        kinds.Should().HaveCount(Gem.Kinds);
        pairs.Should().BeGreaterThan(0, "the second gem is not a copy of the first");
    }

    // A last rough gem frees its slot for one gem only; the second needs room of its own unless every kind but one has it.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void Cut_OfTheLastRoughGem_NeedsRoomForTheWorstRoll(int emptySlots, bool fits)
    {
        InventoryContainer bag = Filled((0, new ItemSlot(Rough, 1)));
        for (int slot = 1; slot <= emptySlots; slot++)
        {
            bag.SetSlot(slot, ItemSlot.Empty);
        }

        SocketAttempt attempt = Apply(GemKit.Wallet(Purse), bag, SocketAction.Cut, 0);

        attempt.IsOk.Should().Be(fits);
        attempt.Error.Should().Be(fits ? SocketError.None : SocketError.BagFull);
    }

    [Fact]
    public void Cut_NeedsNoEmptySlot_WhenEveryKindButNoneHasAStackWithRoomForBoth()
    {
        InventoryContainer bag = Filled((0, new ItemSlot(Rough, 3)));
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            bag.SetSlot(1 + kind, new ItemSlot(GemKit.GemId((GemKind)kind, 1), 48));
        }

        Apply(GemKit.Wallet(Purse), bag, SocketAction.Cut, 0).IsOk.Should().BeTrue();

        // One kind whose stack takes only one more: two of it would need a slot that is not there.
        bag.SetSlot(1, new ItemSlot(GemKit.GemId(GemKind.Ruby, 1), 49));
        Apply(GemKit.Wallet(Purse), bag, SocketAction.Cut, 0).Error.Should().Be(SocketError.BagFull);
    }

    [Fact]
    public void Combine_TurnsThreeGemsIntoOneOfTheNextLevel_AcrossStacks()
    {
        InventoryContainer bag = GemKit.Bag((2, new ItemSlot(Ruby, 1)), (5, new ItemSlot(Ruby, 3)));
        Wallet wallet = GemKit.Wallet(Purse);

        SocketAttempt attempt = Apply(wallet, bag, SocketAction.Combine, 2);

        attempt.Should().Be(new SocketAttempt(SocketError.None, GemKit.GemId(GemKind.Ruby, 2), 20L));
        bag.CountItem(Ruby).Should().Be(1);
        bag.CountItem(GemKit.GemId(GemKind.Ruby, 2)).Should().Be(1);
        wallet.Gold.Should().Be(Purse - 20L);
    }

    // Every level of every kind gives the next for its fee, and level V gives nothing (ADR-226 D1).
    [Fact]
    public void Combine_EveryLevelOfEveryKind_UpToFive_AndNoFurther()
    {
        long[] fees = [20L, 60L, 200L, 600L];
        for (int kind = 0; kind < Gem.Kinds; kind++)
        {
            for (int level = 1; level <= Gem.Levels; level++)
            {
                InventoryContainer bag = GemKit.Bag((0, new ItemSlot(GemKit.GemId((GemKind)kind, level), 3)));
                Wallet wallet = GemKit.Wallet(Purse);

                SocketAttempt attempt = Apply(wallet, bag, SocketAction.Combine, 0);

                if (level == Gem.Levels)
                {
                    attempt.Error.Should().Be(SocketError.NotAGem);
                    wallet.Gold.Should().Be(Purse);
                    continue;
                }

                attempt.Should().Be(new SocketAttempt(SocketError.None, GemKit.GemId((GemKind)kind, level + 1), fees[level - 1]));
                bag.CountItem(GemKit.GemId((GemKind)kind, level + 1)).Should().Be(1);
                wallet.Gold.Should().Be(Purse - fees[level - 1]);
            }
        }
    }

    [Fact]
    public void CombineAll_CarriesWhatOneLevelMakesToTheNext_AndLeavesTheRest()
    {
        // 29 of level I: nine of II and two over; those nine and one more make three of III and one over; then one IV.
        InventoryContainer bag = GemKit.Bag((0, new ItemSlot(Ruby, 29)), (1, new ItemSlot(GemKit.GemId(GemKind.Ruby, 2), 1)), (2, new ItemSlot(Rough, 5)));
        Wallet wallet = GemKit.Wallet(Purse);

        SocketAttempt attempt = CombineAll(wallet, bag, GemKind.Ruby);

        long gold = (9 * 20L) + (3 * 60L) + 200L;
        attempt.Should().Be(new SocketAttempt(SocketError.None, GemKit.GemId(GemKind.Ruby, 4), gold));
        Held(bag, GemKind.Ruby).Should().Equal(2, 1, 0, 1, 0);
        bag.CountItem(Rough).Should().Be(5);
        wallet.Gold.Should().Be(Purse - gold);
    }

    [Fact]
    public void CombineAll_StopsWhereTheGoldEnds_LowestLevelsFirst()
    {
        InventoryContainer bag = GemKit.Bag((0, new ItemSlot(Ruby, 27)));
        Wallet wallet = GemKit.Wallet((9 * 20L) + 60L + 59L);

        SocketAttempt attempt = CombineAll(wallet, bag, GemKind.Ruby);

        attempt.Should().Be(new SocketAttempt(SocketError.None, GemKit.GemId(GemKind.Ruby, 3), 240L));
        Held(bag, GemKind.Ruby).Should().Equal(0, 6, 1, 0, 0);
        wallet.Gold.Should().Be(59L);
    }

    [Theory]
    [InlineData("too few gems", SocketError.NotEnoughGems)]
    [InlineData("too little gold", SocketError.NotEnoughGold)]
    [InlineData("a bag that cannot take what comes out", SocketError.BagFull)]
    [InlineData("a kind there is not", SocketError.InvalidRequest)]
    public void CombineAll_ThatIsRefused_ChangesNoItemAndNoGold(string refusal, SocketError expected)
    {
        (InventoryContainer bag, long gold, GemKind kind) = refusal switch
        {
            "too few gems" => (GemKit.Bag((0, new ItemSlot(Ruby, 2))), Purse, GemKind.Ruby),
            "too little gold" => (GemKit.Bag((0, new ItemSlot(Ruby, 3))), 19L, GemKind.Ruby),
            "a bag that cannot take what comes out" => (Filled((0, new ItemSlot(Ruby, 4))), Purse, GemKind.Ruby),
            _ => (GemKit.Bag((0, new ItemSlot(Ruby, 3))), Purse, (GemKind)Gem.Kinds),
        };
        ItemSlot[] before = bag.Slots.ToArray();
        Wallet wallet = GemKit.Wallet(gold);

        SocketAttempt attempt = CombineAll(wallet, bag, kind);

        attempt.Error.Should().Be(expected);
        bag.Slots.ToArray().Should().Equal(before);
        wallet.Gold.Should().Be(gold);
    }

    [Theory]
    [InlineData("wrong slot", SocketError.InvalidRequest)]
    [InlineData("insert into an item without sockets", SocketError.NotSocketable)]
    [InlineData("insert into a socket the item does not have", SocketError.NotSocketable)]
    [InlineData("insert into a full socket", SocketError.SocketFull)]
    [InlineData("insert into a socket not drilled", SocketError.NotDrilled)]
    [InlineData("insert a non-gem", SocketError.NotAGem)]
    [InlineData("insert with no gold", SocketError.NotEnoughGold)]
    [InlineData("remove from an empty socket", SocketError.SocketEmpty)]
    [InlineData("remove with no gold", SocketError.NotEnoughGold)]
    [InlineData("remove into a full bag", SocketError.BagFull)]
    [InlineData("cut a non-gem", SocketError.NotAGem)]
    [InlineData("cut into a full bag", SocketError.BagFull)]
    [InlineData("combine two gems", SocketError.NotEnoughGems)]
    [InlineData("combine a level five gem", SocketError.NotAGem)]
    [InlineData("combine with no gold", SocketError.NotEnoughGold)]
    [InlineData("combine into a full bag", SocketError.BagFull)]
    public void ARefusal_ChangesNoItemAndNoGold(string refusal, SocketError expected)
    {
        (InventoryContainer bag, long gold, SocketAction action, int slot, int socket, int gemSlot) = Refusal(refusal);
        ItemSlot[] before = bag.Slots.ToArray();
        Wallet wallet = GemKit.Wallet(gold);

        SocketAttempt attempt = Apply(wallet, bag, action, slot, socket, gemSlot);

        attempt.Error.Should().Be(expected);
        bag.Slots.ToArray().Should().Equal(before);
        wallet.Gold.Should().Be(gold);
    }

    private static (InventoryContainer Bag, long Gold, SocketAction Action, int Slot, int Socket, int GemSlot) Refusal(string name)
    {
        ItemSlot saber = GemKit.Gear("emberite_saber");
        ItemSlot full = GemKit.Gear("emberite_saber", s_ruby);
        ItemSlot ruby = new(Ruby, 1);
        return name switch
        {
            "wrong slot" => (GemKit.Bag((1, ruby)), Purse, SocketAction.Insert, 0, 0, 1),
            "insert into an item without sockets" => (GemKit.Bag((0, GemKit.Gear("wood_sword")), (1, ruby)), Purse, SocketAction.Insert, 0, 0, 1),
            "insert into a socket the item does not have" => (GemKit.Bag((0, GemKit.Gear("crystal_staff")), (1, ruby)), Purse, SocketAction.Insert, 0, 1, 1),
            "insert into a full socket" => (GemKit.Bag((0, full), (1, ruby)), Purse, SocketAction.Insert, 0, 0, 1),
            "insert into a socket not drilled" => (GemKit.Bag((0, GemKit.Fresh("emberite_saber")), (1, ruby)), Purse, SocketAction.Insert, 0, 0, 1),
            "insert a non-gem" => (GemKit.Bag((0, saber), (1, new ItemSlot(Rough, 1))), Purse, SocketAction.Insert, 0, 0, 1),
            "insert with no gold" => (GemKit.Bag((0, saber), (1, ruby)), 249L, SocketAction.Insert, 0, 0, 1),
            "remove from an empty socket" => (GemKit.Bag((0, saber)), Purse, SocketAction.Remove, 0, 0, 0),
            "remove with no gold" => (GemKit.Bag((0, full)), 999L, SocketAction.Remove, 0, 0, 0),
            "remove into a full bag" => (Filled((0, full)), Purse, SocketAction.Remove, 0, 0, 0),
            "cut a non-gem" => (GemKit.Bag((0, ruby)), Purse, SocketAction.Cut, 0, 0, 0),
            "cut into a full bag" => (Filled((0, new ItemSlot(Rough, 2))), Purse, SocketAction.Cut, 0, 0, 0),
            "combine two gems" => (GemKit.Bag((0, new ItemSlot(Ruby, 2))), Purse, SocketAction.Combine, 0, 0, 0),
            "combine a level five gem" => (GemKit.Bag((0, new ItemSlot(GemKit.GemId(GemKind.Ruby, 5), 3))), Purse, SocketAction.Combine, 0, 0, 0),
            "combine with no gold" => (GemKit.Bag((0, new ItemSlot(Ruby, 3))), 19L, SocketAction.Combine, 0, 0, 0),
            _ => (Filled((0, new ItemSlot(Ruby, 4))), Purse, SocketAction.Combine, 0, 0, 0),
        };
    }

    private static int[] Held(InventoryContainer bag, GemKind kind) =>
        [.. Enumerable.Range(1, Gem.Levels).Select(level => bag.CountItem(GemKit.GemId(kind, level)))];

    private static SocketAttempt CombineAll(Wallet wallet, InventoryContainer bag, GemKind kind)
    {
        DeterministicRandom random = new(7UL);
        return GemWorkshop.TryApply(GemKit.Economy.ItemRules, wallet, bag, new SocketOrder(SocketAction.CombineAll, SlotIndex: 0, Kind: kind), ref random);
    }

    // Every other bag slot holds an unrelated item.
    private static InventoryContainer Filled(params (int Slot, ItemSlot Item)[] items)
    {
        InventoryContainer bag = GemKit.Bag(items);
        foreach (int slot in Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Where(s => bag.GetSlot(s).IsEmpty))
        {
            bag.SetSlot(slot, GemKit.Gear("wood_sword"));
        }

        return bag;
    }

    private static SocketAttempt Apply(Wallet wallet, InventoryContainer bag, SocketAction action, int slot, int socket = 0, int gemSlot = 0)
    {
        DeterministicRandom random = new(7UL);
        return GemWorkshop.TryApply(
            GemKit.Economy.ItemRules,
            wallet,
            bag,
            new SocketOrder(action, SlotIndex: slot, SocketIndex: socket, GemSlotIndex: gemSlot),
            ref random);
    }
}

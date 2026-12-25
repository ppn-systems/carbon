// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Economy.Config;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>Pure guild vault rules (ADR-085 D1, D2).</summary>
public sealed class GuildVaultRulesTests
{
    [Theory]
    [InlineData(0L, 1, 18, 10_000L)]
    [InlineData(9_999L, 1, 18, 10_000L)]
    [InlineData(10_000L, 2, 27, 35_000L)]
    [InlineData(35_000L, 3, 36, 95_000L)]
    [InlineData(95_000L, 4, 45, 245_000L)]
    [InlineData(244_999L, 4, 45, 245_000L)]
    [InlineData(245_000L, 5, 54, 0L)]
    public void Progress_DonatedGold_ReachesTheLevelAtTheExactThreshold(long donated, int level, int slots, long next)
    {
        GuildVaultProgress progress = GuildVaultRules.Progress(new GuildConfig(), donated);

        Assert.Equal(((byte)level, (byte)slots, next), (progress.Level, progress.Slots, progress.NextLevelGold));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(17, 1)]
    [InlineData(18, 2)]
    [InlineData(26, 2)]
    [InlineData(27, 3)]
    [InlineData(53, 5)]
    public void OpeningLevel_IsTheFirstLevelWhoseRoomsHoldIt(int room, int level)
    {
        Assert.Equal(level, GuildVaultRules.OpeningLevel(room));
        Assert.True(room < GuildVaultRules.Rooms(level));
        Assert.True(level == 1 || room >= GuildVaultRules.Rooms(level - 1));
    }

    [Theory]
    [InlineData(18, 27, true)]
    [InlineData(18, 36, false)]
    [InlineData(27, 36, false)]
    public void VaultTable_ThatOpensOtherRoomsThanTheRule_IsRefused(int first, int second, bool valid)
    {
        EconomyConfig config = new();
        config.Guild.VaultLevels = [new() { Gold = 0, Slots = first }, new() { Gold = 100, Slots = second }];

        Exception? refused = Record.Exception(config.Validate);

        Assert.Equal(valid, refused is null);
    }

    [Fact]
    public void Progress_AfterThresholdsAreRaised_NeverTakesALevelAway()
    {
        GuildVaultProgress progress = GuildVaultRules.Progress(new GuildConfig(), donated: 0L, floorLevel: 3);

        Assert.Equal((byte)3, progress.Level);
    }

    [Fact]
    public void Deposit_PastTheLevelsCapacity_LeavesTheBagAlone()
    {
        InventoryContainer bag = new(64);
        bag.SetSlot(0, new ItemSlot(7, 1));
        ItemSlot[] vault = new ItemSlot[54];
        Array.Fill(vault, new ItemSlot(8, 1), 0, 18);

        ItemSlot moved = GuildVaultRules.Deposit(bag, vault, capacity: 18, bagSlot: 0, vaultSlot: GuildVaultRules.AnySlot, quantity: 0, maxStack: 1);
        ItemSlot locked = GuildVaultRules.Deposit(bag, vault, capacity: 18, bagSlot: 0, vaultSlot: 18, quantity: 0, maxStack: 1);

        Assert.Equal((true, true, 1), (moved.IsEmpty, locked.IsEmpty, bag.GetSlot(0).Quantity));
        Assert.True(vault[18].IsEmpty);
    }
}

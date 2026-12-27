// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Contracts.Social.GuildVault.S2C;
using Xunit;

namespace Carbon.Contracts.Tests;

/// <summary>Wire contracts of the guild vault (ADR-085 D9).</summary>
public sealed class GuildVaultPacketTests
{
    [Fact]
    public void Command_RoundTrip_KeepsEveryField()
    {
        using GuildVaultCommand command = new()
        {
            Action = GuildVaultAction.Withdraw,
            VaultSlot = 53,
            BagSlot = 35,
            Quantity = 7,
            ExpectedItemId = 1234,
            Gold = 150_000L,
        };
        using GuildVaultCommand copy = GuildVaultCommand.Deserialize(command.Serialize());

        Assert.Equal(
            (GuildVaultAction.Withdraw, (byte)53, (ushort)35, (ushort)7, (ushort)1234, 150_000L),
            (copy.Action, copy.VaultSlot, copy.BagSlot, copy.Quantity, copy.ExpectedItemId, copy.Gold));
    }

    [Fact]
    public void Status_RoundTrip_KeepsEveryField()
    {
        using GuildVaultChangedEvent status = new()
        {
            Result = GuildVaultResult.DailyLimit,
            Action = GuildVaultAction.Withdraw,
            Level = 3,
            SlotCount = 36,
            Donated = 40_000L,
            LevelGold = 35_000L,
            NextLevelGold = 95_000L,
            WithdrawalsLeft = 2,
            SlotIndices = [4],
            ItemIds = [9],
            Quantities = [3],
            Durabilities = [12.5f],
            UpgradeLevels = [6],
            FreshnessSeconds = [45.5f],
            EnchantLines = [0x8301_0204UL],
            EnchantCounts = [2],
        };
        using GuildVaultChangedEvent copy = GuildVaultChangedEvent.Deserialize(status.Serialize());

        Assert.Equal(
            (status.Result, status.Action, status.Level, status.SlotCount, status.Donated, status.LevelGold, status.NextLevelGold, status.WithdrawalsLeft),
            (copy.Result, copy.Action, copy.Level, copy.SlotCount, copy.Donated, copy.LevelGold, copy.NextLevelGold, copy.WithdrawalsLeft));
        Assert.Equal(status.SlotIndices, copy.SlotIndices);
        Assert.Equal(status.ItemIds, copy.ItemIds);
        Assert.Equal(status.Quantities, copy.Quantities);
        Assert.Equal(status.Durabilities, copy.Durabilities);
        Assert.Equal(status.UpgradeLevels, copy.UpgradeLevels);
        Assert.Equal(status.FreshnessSeconds, copy.FreshnessSeconds);
        Assert.Equal(status.EnchantLines, copy.EnchantLines);
        Assert.Equal(status.EnchantCounts, copy.EnchantCounts);
    }

    [Fact]
    public void Log_RoundTrip_KeepsEveryLine()
    {
        using GuildVaultLogChangedEvent log = new()
        {
            Names = ["Ann", "Bình"],
            Kinds = [(byte)GuildVaultLogKind.Donate, (byte)GuildVaultLogKind.Withdraw],
            ItemIds = [0, 9],
            Amounts = [150_000L, 3L],
            UnixSeconds = [1_800_000_000L, 1_800_000_100L],
        };
        using GuildVaultLogChangedEvent copy = GuildVaultLogChangedEvent.Deserialize(log.Serialize());

        Assert.Equal(log.Names, copy.Names);
        Assert.Equal(log.Kinds, copy.Kinds);
        Assert.Equal(log.ItemIds, copy.ItemIds);
        Assert.Equal(log.Amounts, copy.Amounts);
        Assert.Equal(log.UnixSeconds, copy.UnixSeconds);
    }
}

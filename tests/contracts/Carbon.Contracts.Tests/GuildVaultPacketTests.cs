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
            Level = 3,
            SlotCount = 36,
            Donated = 40_000L,
            LevelGold = 35_000L,
            NextLevelGold = 95_000L,
            WithdrawalsLeft = 2,
            Slots =
            [
                new()
                {
                    SlotIndex = 4,
                    Stack = new()
                    {
                        ItemId = 9,
                        Quantity = 3,
                        Durability = 12.5f,
                        UpgradeLevel = 6,
                        EnchantLines = 0x8301_0204UL,
                        EnchantCount = 2,
                    },
                    FreshnessSeconds = 45.5f,
                },
            ],
        };
        using GuildVaultChangedEvent copy = GuildVaultChangedEvent.Deserialize(status.Serialize());

        Assert.Equal(
            (status.Result, status.Level, status.SlotCount, status.Donated, status.LevelGold, status.NextLevelGold, status.WithdrawalsLeft),
            (copy.Result, copy.Level, copy.SlotCount, copy.Donated, copy.LevelGold, copy.NextLevelGold, copy.WithdrawalsLeft));
        Assert.Equal(status.Slots, copy.Slots);
    }

    [Fact]
    public void Log_RoundTrip_KeepsEveryLine()
    {
        using GuildVaultLogChangedEvent log = new()
        {
            Lines =
            [
                new() { Name = "Ann", Kind = GuildVaultLogKind.Donate, Amount = 150_000L, AtUnixMs = 1_800_000_000_000L },
                new() { Name = "Bình", Kind = GuildVaultLogKind.Withdraw, ItemId = 9, Amount = 3L, AtUnixMs = 1_800_000_100_000L },
            ],
        };
        using GuildVaultLogChangedEvent copy = GuildVaultLogChangedEvent.Deserialize(log.Serialize());

        Assert.Equal(log.Lines, copy.Lines);
    }
}

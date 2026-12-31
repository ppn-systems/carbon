// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Testing;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client side of the guild vault (ADR-085): it keeps what was pushed only while the window is wanted.</summary>
public sealed class GuildVaultClientTests
{
    [Fact]
    public void Status_WhileTheWindowIsNotWanted_IsIgnored()
    {
        GuildVaultSession vault = new(Outbox.Offline, static () => { });
        using GuildVaultChangedEvent push = Status(GuildVaultResult.Ok, slotCount: 18);

        vault.OnStatus(push);
        Assert.Null(vault.Active);

        _ = vault.TryOpen();
        vault.OnStatus(push);
        Assert.NotNull(vault.Active);

        vault.Close();
        vault.OnStatus(push);
        Assert.Null(vault.Active);
    }

    [Fact]
    public void Status_WithoutAVault_ClosesTheWindowOnlyWhenTheRightToSeeItIsGone()
    {
        GuildVaultSession vault = new(Outbox.Offline, static () => { });
        _ = vault.TryOpen();
        using GuildVaultChangedEvent open = Status(GuildVaultResult.Ok, slotCount: 18);
        vault.OnStatus(open);

        using GuildVaultChangedEvent busy = Status(GuildVaultResult.Unavailable, slotCount: 0);
        vault.OnStatus(busy);
        Assert.NotNull(vault.Active);
        Assert.Equal(GuildVaultResult.Unavailable, vault.TryTakeRefusal());
        Assert.Equal(GuildVaultResult.Ok, vault.TryTakeRefusal());

        using GuildVaultChangedEvent kicked = Status(GuildVaultResult.NotInGuild, slotCount: 0);
        vault.OnStatus(kicked);
        Assert.Null(vault.Active);
    }

    [Fact]
    public void Status_FillsSlotsAndKeepsTheLog()
    {
        GuildVaultSession vault = new(Outbox.Offline, static () => { });
        _ = vault.TryOpen();
        using GuildVaultChangedEvent status = Status(GuildVaultResult.Ok, slotCount: 27);
        status.Slots = [new ItemSlotWire { SlotIndex = 20, Stack = new ItemStackWire { ItemId = 9, Quantity = 4, UpgradeLevel = 6 } }];
        vault.OnStatus(status);
        using GuildVaultLogChangedEvent log = new() { Lines = [new GuildVaultLogLineWire { Name = "Ann", Kind = (GuildVaultLogKind)1, ItemId = 9, Amount = 4L, AtUnixMs = 5000L }] };
        vault.OnLog(log);
        vault.OnStatus(status);

        Assert.Equal((9u, 4, (byte)6), (vault.Active!.Slots[20].ItemId, vault.Active.Slots[20].Quantity, vault.Active.Slots[20].UpgradeLevel));
        Assert.Equal("Ann", Assert.Single(vault.Active.Log).Name);
    }

    [Fact]
    public void Labels_OfAnUnchangedVault_AllocateNothing()
    {
        GuildVaultContents vault = new(2, 27, 10_000L, 10_000L, 35_000L, 5, new ItemSlot[54], [new GuildVaultLine("Ann", GuildVaultLogKind.Donate, 0u, 100L, 5L)]);
        IWorldInventoryView inventory = Substitute.For<IWorldInventoryView>();
        GuildVaultLabels labels = new();
        labels.Refresh(vault, -1, inventory, null, 0f);
        Assert.Single(labels.Log.ToArray());

        AllocationResult window = AllocationProbe.Measure(100, warmupIterations: 100, _ => labels.Refresh(vault, -1, inventory, null, 0f));

        Assert.True(window.Bytes == 0L, window.ToString());
    }

    [Fact]
    public void GuildChest_IsTheSkyhavenTileTheMapNames()
    {
        Assert.True(GuildVaultChest.TryGet("skyhaven", out int x, out int y));
        Assert.Equal((6, -2), (x, y));
        Assert.False(GuildVaultChest.TryGet("overworld", out _, out _));
    }

    private static GuildVaultChangedEvent Status(GuildVaultResult result, byte slotCount) =>
        new() { Result = result, Level = 1, SlotCount = slotCount, NextLevelGold = 10_000L, WithdrawalsLeft = 5 };
}

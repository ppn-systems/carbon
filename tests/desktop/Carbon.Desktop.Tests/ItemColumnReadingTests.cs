// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Contracts.Items.Storage.S2C;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Desktop.Networking.Auction;
using Carbon.Desktop.Networking.Mail;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Items.Enchanting;
using Carbon.Items.Sockets;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Every session that reads items sent as columns builds the same slot from them: a row keeps each value its columns hold,
/// a column that stops short gives zero, and a row without a quantity is empty.
/// </summary>
public sealed class ItemColumnReadingTests
{
    private static readonly ushort[] s_ids = [9, 5, 7];
    private static readonly int[] s_quantities = [2, 3, 0];
    private static readonly float[] s_durabilities = [7.5f];
    private static readonly byte[] s_upgrades = [3];
    private static readonly float[] s_freshness = [4f];
    private static readonly ulong[] s_lines = [0x0102UL];
    private static readonly byte[] s_counts = [2];
    private static readonly ushort[] s_sockets = [0x0401];

    private static ItemSlot Full(float freshness) => new(
        9,
        2,
        Durability: 7.5f,
        UpgradeLevel: 3,
        FreshnessSeconds: freshness,
        Enchantments: new ItemEnchantments(0x0102UL, 2), Sockets: new ItemSockets(0x0401));

    private static ItemSlot Bare => new(5, 3);

    [Fact]
    public void Auction_ReadsEveryColumn()
    {
        AuctionSession auction = new(Outbox.Offline);
        _ = auction.TryOpen();
        using OwnAuctionsChangedEvent own = new()
        {
            ListingCount = 3,
            Ids = [1UL, 2UL, 3UL],
            Gold = [1L, 1L, 1L],
            SecondsLeft = [1, 1, 1],
            ItemIds = s_ids,
            Quantities = s_quantities,
            Durabilities = s_durabilities,
            UpgradeLevels = s_upgrades,
            EnchantLines = s_lines,
            EnchantCounts = s_counts,
            Sockets = s_sockets,
        };
        using ListAuctionsReply page = new();
        auction.OnPage(page);
        auction.OnOwnStatus(own);

        Assert.Equal(Full(0f), auction.Active!.Mine[0].Item);
        Assert.Equal(Bare, auction.Active.Mine[1].Item);
        Assert.True(auction.Active.Mine[2].Item.IsEmpty);
    }

    [Fact]
    public void Mail_ReadsEveryColumn()
    {
        MailSession mail = new(Outbox.Offline);
        _ = mail.TryOpen();
        using ListMailReply page = new()
        {
            Ids = [1UL],
            LetterFlags = [0],
            SenderNames = ["Ann"],
            Texts = [""],
            Gold = [0L],
            SecondsLeft = [1],
            ItemCounts = [3],
            ItemIds = s_ids,
            Quantities = s_quantities,
            Durabilities = s_durabilities,
            UpgradeLevels = s_upgrades,
            EnchantLines = s_lines,
            EnchantCounts = s_counts,
            Sockets = s_sockets,
        };
        mail.OnPage(page);

        ItemSlot[] items = [.. mail.Active!.Letters[0].Items];
        Assert.Equal(Full(0f), items[0]);
        Assert.Equal(Bare, items[1]);
        Assert.True(items[2].IsEmpty);
    }

    [Fact]
    public void PlayerTrade_ReadsEveryColumn()
    {
        using PlayerTradeChangedEvent status = new()
        {
            MyLineCount = 3,
            BagSlots = [0, 1, 2],
            ItemIds = s_ids,
            Quantities = [2, 3, 0],
            Durabilities = s_durabilities,
            UpgradeLevels = s_upgrades,
            EnchantLines = s_lines,
            EnchantCounts = s_counts,
            Sockets = s_sockets,
        };

        PlayerTradeView view = PlayerTradeSession.ToView(status, DateTimeOffset.UnixEpoch);

        Assert.Equal(Full(0f), view.MyLines[0].Item);
        Assert.Equal(Bare, view.MyLines[1].Item);
        Assert.True(view.MyLines[2].Item.IsEmpty);
    }

    [Fact]
    public void Chest_ReadsEveryColumn()
    {
        ChestSession chest = new(Outbox.Offline, static (_, _, _) => { });
        chest.ExpectTileResponse(1, 2);
        using ChestChangedEvent status = new()
        {
            Status = OpStatus.Ok,
            TileX = 1,
            TileY = 2,
            SlotIndices = [4, 5, 6],
            ItemIds = s_ids,
            Quantities = s_quantities,
            Durabilities = s_durabilities,
            UpgradeLevels = s_upgrades,
            FreshnessSeconds = s_freshness,
            EnchantLines = s_lines,
            EnchantCounts = s_counts,
            Sockets = s_sockets,
        };
        chest.OnStatus(status);

        Assert.Equal(Full(4f), chest.Active!.Slots[4]);
        Assert.Equal(Bare, chest.Active.Slots[5]);
        Assert.Equal(ItemSlot.Empty, chest.Active.Slots[6]);
    }

    [Fact]
    public void GuildVault_ReadsEveryColumn()
    {
        GuildVaultSession vault = new(Outbox.Offline, static () => { });
        _ = vault.TryOpen();
        using GuildVaultChangedEvent status = new()
        {
            SlotCount = 18,
            SlotIndices = [4, 5, 6],
            ItemIds = s_ids,
            Quantities = s_quantities,
            Durabilities = s_durabilities,
            UpgradeLevels = s_upgrades,
            FreshnessSeconds = s_freshness,
            EnchantLines = s_lines,
            EnchantCounts = s_counts,
            Sockets = s_sockets,
        };
        vault.OnStatus(status);

        Assert.Equal(Full(4f), vault.Active!.Slots[4]);
        Assert.Equal(Bare, vault.Active.Slots[5]);
        Assert.Equal(ItemSlot.Empty, vault.Active.Slots[6]);
    }
}

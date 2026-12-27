// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Auctions.S2C;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Mail.S2C;
using Carbon.Contracts.Items.Storage.S2C;
using Carbon.Contracts.Social.GuildVault.S2C;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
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
/// Every session that reads items sent as rows builds the same slot from them: a slot keeps each value its row holds, a value
/// left out is zero, and a row without a quantity is empty.
/// </summary>
public sealed class ItemRowReadingTests
{
    private static readonly ItemStackWire s_full = new()
    {
        ItemId = 9,
        Quantity = 2,
        Durability = 7.5f,
        UpgradeLevel = 3,
        EnchantLines = 0x0102UL,
        EnchantCount = 2,
        Sockets = 0x0401,
    };

    private static readonly ItemStackWire s_bare = new() { ItemId = 5, Quantity = 3 };

    private static readonly ItemStackWire s_none = new() { ItemId = 7 };

    private static ItemSlot Full(float freshness) => new(
        9,
        2,
        Durability: 7.5f,
        UpgradeLevel: 3,
        FreshnessSeconds: freshness,
        Enchantments: new ItemEnchantments(0x0102UL, 2), Sockets: new ItemSockets(0x0401));

    private static ItemSlot Bare => new(5, 3);

    private static ItemSlotWire[] Slots() =>
    [
        new ItemSlotWire { SlotIndex = 4, Stack = s_full, FreshnessSeconds = 4f },
        new ItemSlotWire { SlotIndex = 5, Stack = s_bare },
        new ItemSlotWire { SlotIndex = 6, Stack = s_none },
    ];

    [Fact]
    public void Auction_ReadsEveryField()
    {
        AuctionSession auction = new(Outbox.Offline);
        _ = auction.TryOpen();
        using OwnAuctionsReply own = new()
        {
            Listings =
            [
                new OwnListingWire { ListingId = 1UL, Price = 1L, SecondsLeft = 1, Stack = s_full },
                new OwnListingWire { ListingId = 2UL, Price = 1L, SecondsLeft = 1, Stack = s_bare },
                new OwnListingWire { ListingId = 3UL, Price = 1L, SecondsLeft = 1, Stack = s_none },
            ],
        };
        using ListAuctionsReply page = new();
        auction.OnPage(page);
        auction.OnOwnStatus(own);

        Assert.Equal(Full(0f), auction.Active!.Mine[0].Item);
        Assert.Equal(Bare, auction.Active.Mine[1].Item);
        Assert.True(auction.Active.Mine[2].Item.IsEmpty);
    }

    [Fact]
    public void Mail_ReadsEveryField()
    {
        MailSession mail = new(Outbox.Offline);
        _ = mail.TryOpen();
        using ListMailReply page = new()
        {
            Letters = [new MailLetterWire { MailId = 1UL, SenderName = "Ann", Text = "", SecondsLeft = 1, Items = [s_full, s_bare, s_none] }],
        };
        mail.OnPage(page);

        ItemSlot[] items = [.. mail.Active!.Letters[0].Items];
        Assert.Equal(Full(0f), items[0]);
        Assert.Equal(Bare, items[1]);
        Assert.True(items[2].IsEmpty);
    }

    [Fact]
    public void PlayerTrade_ReadsEveryField()
    {
        using PlayerTradeChangedEvent status = new()
        {
            MyLines =
            [
                new TradeLineWire { BagSlot = 0, Stack = s_full },
                new TradeLineWire { BagSlot = 1, Stack = s_bare },
                new TradeLineWire { BagSlot = 2, Stack = s_none },
            ],
        };

        PlayerTradeView view = PlayerTradeSession.ToView(status, DateTimeOffset.UnixEpoch);

        Assert.Equal(Full(0f), view.MyLines[0].Item);
        Assert.Equal(Bare, view.MyLines[1].Item);
        Assert.True(view.MyLines[2].Item.IsEmpty);
    }

    [Fact]
    public void Chest_ReadsEveryField()
    {
        ChestSession chest = new(Outbox.Offline, static (_, _, _) => { });
        chest.ExpectTileResponse(1, 2);
        using ChestChangedEvent status = new() { Status = OpStatus.Ok, TileX = 1, TileY = 2, Slots = Slots() };
        chest.OnStatus(status);

        Assert.Equal(Full(4f), chest.Active!.Slots[4]);
        Assert.Equal(Bare, chest.Active.Slots[5]);
        Assert.Equal(ItemSlot.Empty, chest.Active.Slots[6]);
    }

    [Fact]
    public void GuildVault_ReadsEveryField()
    {
        GuildVaultSession vault = new(Outbox.Offline, static () => { });
        _ = vault.TryOpen();
        using GuildVaultChangedEvent status = new() { SlotCount = 18, Slots = Slots() };
        vault.OnStatus(status);

        Assert.Equal(Full(4f), vault.Active!.Slots[4]);
        Assert.Equal(Bare, vault.Active.Slots[5]);
        Assert.Equal(ItemSlot.Empty, vault.Active.Slots[6]);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Globalization;
using System.Linq;
using Carbon.Application.World;
using Carbon.Application.World.Players;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using FluentAssertions;

namespace Carbon.Host.Tests;

/// <summary>
/// What one payment did to a player, on one line: the slots told in their order, the money, the wallet messages and
/// whether the bag is marked for the save. The tables of the paying services compare these lines (prompt 199).
/// </summary>
internal sealed class PaymentPicture
{
    private readonly PlayerState _player;
    private readonly RecordingOutboundSink _sink;
    private readonly long _gold;
    private readonly long _diamonds;

    private PaymentPicture(PlayerState player, RecordingOutboundSink sink)
    {
        _player = player;
        _sink = sink;
        _gold = player.Wallet.Gold;
        _diamonds = player.Wallet.Diamonds;
    }

    /// <summary>Starts watching just before the payment.</summary>
    public static PaymentPicture Take(PlayerState player, RecordingOutboundSink sink)
    {
        sink.SlotChanges.Clear();
        sink.WalletSyncs.Clear();
        player.IsInventoryDirty = false;
        return new PaymentPicture(player, sink);
    }

    /// <summary>Fills the empty bag slots with tools, which stack with nothing, but the last <paramref name="free"/>.</summary>
    public static void LeaveFree(PlayerState player, int free)
    {
        InventoryContainer bag = player.Inventory;
        int[] empty = [.. Enumerable.Range(0, PlayerInventoryLayout.BagLimit).Where(i => bag.GetSlot(i).IsEmpty)];
        foreach (int slot in empty.Take(empty.Length - free))
        {
            bag.SetSlot(slot, new ItemSlot(StarterGameCatalog.WoodAxe, 1));
        }
    }

    /// <summary>Leaves the purse no room for more gold.</summary>
    public static void FillPurse(PlayerState player) =>
        player.Wallet.TryCredit(CurrencyKind.Gold, player.Wallet.GoldCap - player.Wallet.Gold, CurrencyReason.Admin).IsOk.Should().BeTrue();

    /// <summary>Locks the bag as a running guild vault commit does: it holds the character's saves.</summary>
    public static void Lock(AuthoritativeWorld world, PlayerState player)
    {
        lock (world.Gate)
        {
            world.Features.Persistence.Hold(player.SourceCharacter.Id);
        }
    }

    /// <summary>Reads the line, after the messages of the tick were sent.</summary>
    public string Read()
    {
        ulong connection = _player.Session.ConnectionId;
        string slots = string.Join(' ', _sink.SlotChanges.Where(c => c.ConnectionId == connection)
            .Select(c => string.Create(CultureInfo.InvariantCulture, $"{c.SlotIndex}:{c.ItemId}x{c.Quantity}")));
        return string.Create(
            CultureInfo.InvariantCulture,
            $"slots[{slots}] gold {_player.Wallet.Gold - _gold} diamonds {_player.Wallet.Diamonds - _diamonds} wallet {_sink.WalletSyncs.Count(w => w.ConnectionId == connection)} bag {(_player.IsInventoryDirty ? "marked" : "unmarked")}");
    }
}

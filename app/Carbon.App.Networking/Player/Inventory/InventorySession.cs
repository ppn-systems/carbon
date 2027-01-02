// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Catalogs;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.Contracts.Items.Bags.S2C;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Items.Containers;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.App.Networking.Player.Inventory;

/// <summary>The two pushes about the bag, handed on to the bag, the list being read and what the player is told.</summary>
/// <param name="bag">The bag.</param>
/// <param name="filling">The list being read, if one is.</param>
/// <param name="news">What is told of gains.</param>
/// <param name="items">The item names.</param>
/// <param name="avatar">The player's own character.</param>
/// <param name="feedback">Where notices go.</param>
internal sealed class InventorySession(
    InventoryBag bag,
    InventoryFilling filling,
    InventoryGainTracker news,
    SyncedItemCatalog items,
    LocalAvatar avatar,
    SessionFeedback feedback) : SessionFeature
{
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly InventoryFilling _filling = filling ?? throw new ArgumentNullException(nameof(filling));
    private readonly InventoryGainTracker _news = news ?? throw new ArgumentNullException(nameof(news));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly SessionFeedback _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));

    private uint _openingSerial;

    /// <summary>Gets the last bag opened (ADR-230) since the last sign-out or entry.</summary>
    public BagOpeningView? BagOpening { get; private set; }

    public void OnBagOpened(ItemBagOpenedEvent pkt)
    {
        lock (_bag.Gate)
        {
            for (int i = 0; i < pkt.Drops.Length; i++)
            {
                _news.NoteRevealedLocked(pkt.Drops[i].ItemId, pkt.Drops[i].Count);
            }

            // The packet goes back to its pool: the view keeps copies.
            this.BagOpening = new BagOpeningView(
                ++_openingSerial, pkt.BagItemId, [.. pkt.Drops], [.. pkt.Passing]);
        }
    }

    /// <summary>
    /// Forgets the opening, so that a screen built later does not tell it again; the caller holds the bag's gate.
    /// The serial keeps rising, so the next opening still reads as new.
    /// </summary>
    public void ForgetOpeningLocked() => this.BagOpening = null;

    public void OnSlotChanged(InventorySlotChangedEvent pkt)
    {
        int slotIndex = pkt.Slot.SlotIndex;
        ItemSlot next = pkt.Slot.ToItem();
        lock (_bag.Gate)
        {
            _filling.PushLocked(slotIndex, in next);
            if (_bag.PutLocked(slotIndex, in next) && _bag.HasArrived)
            {
                _news.TouchLocked();
            }
        }
    }

    // ADR-035: an item about to break, or broken and destroyed. The slot itself arrives in OnSlotChanged.
    public void OnDurabilityAlert(ItemDurabilityAlertEvent pkt)
    {
        lock (_bag.Gate)
        {
            Vector2 localPos = _avatar.PositionLocked;
            DurabilityAlertFeedback.Apply(
                pkt.Kind,
                pkt.ItemId,
                pkt.UpgradeLevel,
                _items.GetDisplayName(pkt.ItemId),
                localPos,
                _feedback.Notices,
                _feedback.Combat,
                _feedback.ItemBreaks);
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions)
    {
        subscriptions.Add(tcp.On<InventorySlotChangedEvent>(this.OnSlotChanged));
        subscriptions.Add(tcp.On<ItemDurabilityAlertEvent>(this.OnDurabilityAlert));
        subscriptions.Add(tcp.On<ItemBagOpenedEvent>(this.OnBagOpened));
    }
}

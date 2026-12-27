// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Containers;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Player;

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

    public void OnSlotChanged(InventorySlotChangedEvent pkt)
    {
        ItemSlot next = new WireItem(
            pkt.Durability, pkt.UpgradeLevel, pkt.EnchantLines, pkt.EnchantCount, pkt.Sockets, pkt.FreshnessSeconds)
            .Read(pkt.ItemId, pkt.Count);
        lock (_bag.Gate)
        {
            _filling.PushLocked(pkt.SlotIndex, in next);
            if (_bag.PutLocked(pkt.SlotIndex, in next) && _bag.HasArrived)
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
    }
}

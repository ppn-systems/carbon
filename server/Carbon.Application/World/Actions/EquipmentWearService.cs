// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Items.Enhancement;
using Carbon.Items.Catalog.Tools;

namespace Carbon.Application.World.Actions;

/// <summary>
/// Applies authoritative durability wear to held tools/weapons and equipped armor, queuing slot updates,
/// critical/break alerts, and derived-stat recomputation when gear shatters.
/// </summary>
internal sealed class EquipmentWearService(
    Func<ItemRules> itemRules,
    OutboundTickBuffer outbound,
    IPlayerActionContext host)
{
    private readonly Func<ItemRules> _itemRules = itemRules ?? throw new ArgumentNullException(nameof(itemRules));
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly IPlayerActionContext _host = host ?? throw new ArgumentNullException(nameof(host));

    /// <summary>
    /// Wears the player's currently held tool/weapon by <paramref name="loss"/>, queuing a break/critical alert and
    /// recomputing derived stats when destroyed.
    /// </summary>
    public bool WearActiveTool(
        PlayerState state,
        in ItemSlot activeSlot,
        float loss,
        out ItemSlot updatedSlot)
    {
        if (state.IsCreative)
        {
            updatedSlot = activeSlot;
            return false;
        }

        DurabilityWearOutcome wear = DurabilityWear.Apply(_itemRules(), in activeSlot, loss);
        updatedSlot = wear.Slot;
        if (!wear.Changed)
        {
            return false;
        }

        ushort slotIndex = state.Session.SelectedHotbarSlot;
        state.Inventory.SetSlot(slotIndex, in updatedSlot);
        this.QueueWearAlert(state, in activeSlot, in wear);
        if (wear.Broke)
        {
            _host.RecomputeDerivedStats(state);
            _host.BroadcastEquipment(state);
            state.IsStatsDirty = true;
        }

        _host.MarkCharacterDirty(state, inventoryChanged: true);
        return true;
    }

    /// <summary>
    /// Wears every equipped armor piece (slots <c>36..39</c>) by <paramref name="loss"/> and pushes each change to the owner.
    /// </summary>
    public void WearArmor(PlayerState victim, float loss)
    {
        if (victim.IsCreative)
        {
            return;
        }

        bool anyBroke = false;
        bool anyChanged = false;
        ItemRules rules = _itemRules();
        for (int sIdx = PlayerInventoryLayout.HeadSlot; sIdx <= PlayerInventoryLayout.FeetSlot; sIdx++)
        {
            if (sIdx >= victim.Inventory.Capacity)
            {
                break;
            }

            ItemSlot slot = victim.Inventory.GetSlot(sIdx);
            DurabilityWearOutcome wear = DurabilityWear.Apply(rules, in slot, loss);
            if (!wear.Changed)
            {
                continue;
            }

            anyChanged = true;
            ItemSlot updated = wear.Slot;
            victim.Inventory.SetSlot(sIdx, in updated);
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(victim.Session.ConnectionId, (ushort)sIdx, updated));
            this.QueueWearAlert(victim, in slot, in wear);
            anyBroke |= wear.Broke;
        }

        if (anyBroke)
        {
            _host.RecomputeDerivedStats(victim);
            _host.BroadcastEquipment(victim);
            victim.IsStatsDirty = true;
        }

        if (anyChanged)
        {
            _host.MarkCharacterDirty(victim, inventoryChanged: true);
        }
    }

    private void QueueWearAlert(PlayerState owner, in ItemSlot before, in DurabilityWearOutcome wear)
    {
        DurabilityAlertKind kind = wear.Broke
            ? DurabilityAlertKind.Broke
            : wear.ReachedCritical ? DurabilityAlertKind.AboutToBreak : DurabilityAlertKind.None;
        if (kind == DurabilityAlertKind.None)
        {
            return;
        }

        _outbound.Pending.DurabilityAlerts.Add(new OutboundDurabilityAlert(
            owner.Session.ConnectionId,
            kind,
            before.ItemId,
            ItemEnhancementPolicy.GetUpgradeLevel(in before)));
    }
}

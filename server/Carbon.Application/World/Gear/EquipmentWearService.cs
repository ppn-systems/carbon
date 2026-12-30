// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Contracts.Items.Inventory;
using Carbon.Items.Catalog;
using Carbon.Items.Catalog.Tools;
using Carbon.Items.Containers;
using Carbon.Items.Enhancement;

namespace Carbon.Application.World.Gear;

/// <summary>
/// Applies authoritative durability wear to held tools/weapons and equipped armor, queuing slot updates,
/// critical/break alerts, and derived-stat recomputation when gear shatters.
/// </summary>
internal sealed class EquipmentWearService(
    WorldTables tables,
    OutboundTickBuffer outbound,
    BagReplicator replicator,
    ICharacterChanges characters,
    IWornGear gear)
{
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly BagReplicator _replicator = replicator ?? throw new ArgumentNullException(nameof(replicator));
    private readonly ICharacterChanges _characters = characters ?? throw new ArgumentNullException(nameof(characters));
    private readonly IWornGear _gear = gear ?? throw new ArgumentNullException(nameof(gear));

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

        DurabilityWearOutcome wear = DurabilityWear.Apply(_tables.ItemRules, in activeSlot, loss);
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
            _gear.RecomputeStats(state);
            _gear.BroadcastEquipment(state);
            state.IsStatsDirty = true;
        }

        _characters.MarkDirty(state, inventoryChanged: true);
        return true;
    }

    /// <summary>Wears the item in the hand as <see cref="WearActiveTool"/> does, and sends the owner the slot it changed.</summary>
    public void WearHeldAndSend(PlayerState state, in ItemSlot activeSlot, float loss)
    {
        if (this.WearActiveTool(state, in activeSlot, loss, out _))
        {
            _replicator.StageSlot(state, state.Session.SelectedHotbarSlot);
        }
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
        ItemRules rules = _tables.ItemRules;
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
            _replicator.StageSlot(victim, (ushort)sIdx);
            this.QueueWearAlert(victim, in slot, in wear);
            anyBroke |= wear.Broke;
        }

        if (anyBroke)
        {
            _gear.RecomputeStats(victim);
            _gear.BroadcastEquipment(victim);
            victim.IsStatsDirty = true;
        }

        if (anyChanged)
        {
            _characters.MarkDirty(victim, inventoryChanged: true);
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

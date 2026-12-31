// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;

namespace Carbon.Application.World.Admin.Acts;

/// <summary>An operator mends and enchants what a player carries. Call under the world lock.</summary>
internal sealed class AdminGear(
    AdminTargets targets,
    WorldTables tables,
    AdminBagChanges changes,
    IWornGear gear,
    PlayerUpdateReplicator updates) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.RepairAll, WorldAdminActionKind.EnchantHeldItem];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.RepairAll ? this.RepairAllLocked(request)
        : this.EnchantHeldLocked(request);

    private WorldAdminOutcome RepairAllLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);

        int repairedCount = 0;
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (slot.IsEmpty || !tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f)
            {
                continue;
            }

            float max = ItemEnhancementRules.GetEffectiveMaxDurability(tables.ItemRules, def, slot.UpgradeLevel);
            if (slot.Durability < max)
            {
                inv.SetSlot(i, slot with { Durability = max });
                repairedCount++;
            }
        }

        if (repairedCount > 0)
        {
            changes.StageLocked(target, before);
            gear.RecomputeStats(target);
            updates.StageStats(target, leveledUp: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, repairedCount.ToString(CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome EnchantHeldLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        int slotIdx = target.Session.SelectedHotbarSlot;
        if (slotIdx < 0 || slotIdx >= target.Inventory.Capacity)
        {
            return WorldAdminOutcome.Failed(OpStatus.Conflict);
        }

        ItemSlot held = target.Inventory.GetSlot(slotIdx);
        if (held.IsEmpty)
        {
            return WorldAdminOutcome.Failed(OpStatus.Conflict);
        }

        EnchantDefinition? matched = null;
        string query = req.StringArg0.Trim();
        if (byte.TryParse(query, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte numericEnchantId) &&
            tables.ItemRules.Enchantments.TryGet(numericEnchantId, out EnchantDefinition? byId))
        {
            matched = byId;
        }
        else
        {
            ReadOnlySpan<EnchantDefinition> allEnchants = tables.ItemRules.Enchantments.All;
            for (int i = 0; i < allEnchants.Length; i++)
            {
                if (string.Equals(allEnchants[i].Code, query, StringComparison.OrdinalIgnoreCase))
                {
                    matched = allEnchants[i];
                    break;
                }
            }
        }

        if (matched is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        byte rank = (byte)Math.Clamp(req.IntArg0 <= 0L ? matched.MaxRank : req.IntArg0, 1L, matched.MaxRank);
        if (held.Enchantments.Contains(matched.Id) ||
            !held.Enchantments.TryAppend(new EnchantLine(matched.Id, rank), out ItemEnchantments updatedEnchants))
        {
            return WorldAdminOutcome.Failed(OpStatus.Forbidden, matched.Code);
        }

        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);
        inv.SetSlot(slotIdx, held with { Enchantments = updatedEnchants });

        changes.StageLocked(target, before);
        gear.RecomputeStats(target);
        updates.StageStats(target, leveledUp: false);
        gear.BroadcastEquipment(target);

        return new WorldAdminOutcome(OpStatus.Ok, matched.Code, rank.ToString(CultureInfo.InvariantCulture));
    }
}

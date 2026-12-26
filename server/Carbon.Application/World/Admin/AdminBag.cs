// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin;

/// <summary>An operator fills and empties a bag. Call under the world lock.</summary>
internal sealed class AdminBag(
    AdminTargets targets,
    WorldTables tables,
    WorldSimulation simulation,
    GroundLootService groundLoot,
    AdminBagChanges changes) : IAdminAct
{
    public ReadOnlySpan<WorldAdminActionKind> Kinds => [WorldAdminActionKind.GiveItem, WorldAdminActionKind.ClearInventory];

    public WorldAdminOutcome RunLocked(WorldAdminRequest request) =>
        request.Kind == WorldAdminActionKind.GiveItem ? this.GiveItemLocked(request)
        : this.ClearInventoryLocked(request);

    private WorldAdminOutcome GiveItemLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (!this.TryResolveItemEntryLocked(req.StringArg0, out ItemCatalogEntry? item) || item is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        int totalCount = (int)Math.Clamp(req.IntArg0, 1L, 9999L);
        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);
        this.AddOrDrop(target, item, totalCount);
        changes.StageLocked(target, before);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            item.Code,
            totalCount.ToString(CultureInfo.InvariantCulture));
    }

    private WorldAdminOutcome ClearInventoryLocked(WorldAdminRequest req)
    {
        PlayerState? target = targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);

        int clearedSlots = 0;
        for (int i = 0; i < PlayerInventoryLayout.BagLimit && i < inv.Capacity; i++)
        {
            if (!inv.GetSlot(i).IsEmpty)
            {
                inv.SetSlot(i, ItemSlot.Empty);
                clearedSlots++;
            }
        }

        changes.StageLocked(target, before);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, clearedSlots.ToString(CultureInfo.InvariantCulture));
    }

    // What the bag has no room for lies at the player's feet.
    private void AddOrDrop(PlayerState target, ItemCatalogEntry item, int totalCount)
    {
        int maxStack = Math.Max(1, item.MaxStack);
        int remaining = totalCount;
        while (remaining > 0)
        {
            int batch = Math.Min(remaining, maxStack);
            ItemSlot incoming = tables.ItemRules.FreshStack(item.Id, batch);
            int overflow = PlayerInventoryLayout.TryAddBagItem(target.Inventory, in incoming, maxStack);
            remaining -= batch;
            if (overflow > 0)
            {
                Vector2 pos = simulation.Entities.GetTransform(target.Entity).Position;
                ItemSlot drop = tables.ItemRules.FreshStack(item.Id, overflow + Math.Max(0, remaining));
                groundLoot.Spawn(pos, in drop);
                break;
            }
        }
    }

    private bool TryResolveItemEntryLocked(string query, out ItemCatalogEntry? entry)
    {
        entry = null;
        if (string.IsNullOrWhiteSpace(query))
        {
            return false;
        }

        string trimmed = query.Trim();
        if (uint.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out uint numericId) &&
            tables.ItemRules.ItemCatalog.TryGet(numericId, out entry))
        {
            return true;
        }

        if (tables.ItemRules.ItemCatalog.TryGetByCode(trimmed, out entry))
        {
            return true;
        }

        ReadOnlySpan<ItemCatalogEntry> all = tables.ItemRules.ItemCatalog.All;
        for (int i = 0; i < all.Length; i++)
        {
            if (string.Equals(all[i].Code, trimmed, StringComparison.OrdinalIgnoreCase))
            {
                entry = all[i];
                return true;
            }
        }

        return false;
    }
}

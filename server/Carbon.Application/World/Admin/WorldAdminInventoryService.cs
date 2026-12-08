// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked inventory, wallet, equipment, and progression admin handler for <see cref="IWorldAdminContext"/> (ADR-065).
/// </summary>
internal sealed class WorldAdminInventoryService
{
    private readonly IWorldAdminContext _world;

    public WorldAdminInventoryService(IWorldAdminContext world) => _world = world;

    public WorldAdminOutcome GiveItemLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        if (!this.TryResolveItemEntryLocked(req.StringArg0, out ItemCatalogEntry? item) || item is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        int totalCount = (int)Math.Clamp(req.IntArg0, 1L, 9999L);
        int maxStack = Math.Max(1, item.MaxStack);
        int remaining = totalCount;

        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);

        while (remaining > 0)
        {
            int batch = Math.Min(remaining, maxStack);
            ItemSlot incoming = new(item.Id, batch, 0UL, item.MaxDurability);
            int overflow = PlayerInventoryLayout.TryAddBagItem(inv, in incoming, maxStack);
            remaining -= batch;
            if (overflow > 0)
            {
                Vector2 pos = _world.Simulation.Entities.GetTransform(target.Entity).Position;
                ItemSlot drop = new(item.Id, overflow + Math.Max(0, remaining), 0UL, item.MaxDurability);
                _world.SpawnGroundLootLocked(pos, in drop);
                break;
            }
        }

        this.StageAdminSlotDiffsLocked(target, before);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            item.Code,
            totalCount.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome ClearInventoryLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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

        this.StageAdminSlotDiffsLocked(target, before);
        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, clearedSlots.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome ModifyCurrencyLocked(WorldAdminRequest req, CurrencyKind kind)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        long delta = req.IntArg0;
        EconomyOutcome econ = delta >= 0L
            ? target.Wallet.TryCredit(kind, delta, CurrencyReason.Admin, _world.CurrentTick)
            : target.Wallet.TrySpend(kind, -delta, CurrencyReason.Admin, _world.CurrentTick);
        if (!econ.IsOk)
        {
            return WorldAdminOutcome.Failed(OpStatus.Conflict);
        }

        target.IsPersistenceDirty = true;
        _world.Outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
            target.Session.ConnectionId,
            target.Wallet.Gold,
            target.Wallet.Diamonds,
            target.Wallet.Sequence));

        long newBalance = kind == CurrencyKind.Gold ? target.Wallet.Gold : target.Wallet.Diamonds;
        return new WorldAdminOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            delta.ToString(CultureInfo.InvariantCulture),
            newBalance.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome RepairAllLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
            if (!slot.IsEmpty && _world.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) && def.MaxDurability > 0f && slot.Durability < def.MaxDurability)
            {
                inv.SetSlot(i, slot with { Durability = def.MaxDurability });
                repairedCount++;
            }
        }

        if (repairedCount > 0)
        {
            this.StageAdminSlotDiffsLocked(target, before);
            _world.RecomputeDerivedStatsLocked(target);
            _world.EnqueueStatsSyncLocked(target, leveledUp: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, repairedCount.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome EnchantHeldLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
            _world.ItemRules.Enchantments.TryGet(numericEnchantId, out EnchantDefinition? byId))
        {
            matched = byId;
        }
        else
        {
            ReadOnlySpan<EnchantDefinition> allEnchants = _world.ItemRules.Enchantments.All;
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

        this.StageAdminSlotDiffsLocked(target, before);
        _world.RecomputeDerivedStatsLocked(target);
        _world.EnqueueStatsSyncLocked(target, leveledUp: false);
        _world.EnqueueEquipmentBroadcastLocked(target, _world.Simulation.Entities.GetTransform(target.Entity).Position);

        return new WorldAdminOutcome(OpStatus.Ok, matched.Code, rank.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome AddXpLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        uint amount = (uint)Math.Clamp(req.IntArg0, 1L, int.MaxValue);
        _world.GrantExperienceLocked(target, amount);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            amount.ToString(CultureInfo.InvariantCulture),
            target.SourceCharacter.Name,
            target.Level.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome SetLevelLocked(WorldAdminRequest req)
    {
        PlayerState? target = _world.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        ushort desired = (ushort)Math.Clamp(req.IntArg0, 1L, _world.Progression.MaxLevel);
        bool levelChanged = target.Level != desired;
        target.Level = desired;
        target.Experience = 0U;
        (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(target);
        _world.RecomputeDerivedStatsLocked(target);
        VitalPools.AddGrowth(_world.Simulation, target, previousMax);
        target.IsStatsDirty = true;
        _world.MarkCharacterDirtyLocked(target, inventoryChanged: false);
        if (levelChanged)
        {
            _world.StageLevelChangeLocked(target);
        }
        if (_world.Simulation.Entities.HasTransform(target.Entity))
        {
            _world.EnqueueEquipmentBroadcastLocked(target, _world.Simulation.Entities.GetTransform(target.Entity).Position);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, desired.ToString(CultureInfo.InvariantCulture));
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
            _world.ItemRules.ItemCatalog.TryGet(numericId, out entry))
        {
            return true;
        }

        if (_world.ItemRules.ItemCatalog.TryGetByCode(trimmed, out entry))
        {
            return true;
        }

        ReadOnlySpan<ItemCatalogEntry> all = _world.ItemRules.ItemCatalog.All;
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

    private void StageAdminSlotDiffsLocked(PlayerState state, ReadOnlySpan<ItemSlot> before)
    {
        ReadOnlySpan<ItemSlot> after = state.Inventory.Slots;
        bool changed = false;
        for (int i = 0; i < after.Length; i++)
        {
            if (before[i] != after[i])
            {
                _world.Outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)i, after[i]));
                changed = true;
            }
        }

        if (changed)
        {
            _world.MarkCharacterDirtyLocked(state, inventoryChanged: true);
        }
    }
}

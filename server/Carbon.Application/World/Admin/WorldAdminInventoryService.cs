// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Loot;
using Carbon.Application.World.Replication;
using Carbon.Simulation.World;
using System;
using System.Globalization;
using System.Numerics;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Items.Enhancement;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Admin;

/// <summary>
/// Tick-locked inventory, wallet, equipment, and progression admin handler (ADR-065).
/// </summary>
internal sealed class WorldAdminInventoryService
{
    private readonly WorldSimulation _simulation;
    private readonly OutboundTickBuffer _outbound;
    private readonly WorldTables _tables;
    private readonly GroundLootService _groundLoot;
    private readonly IAdminTargets _targets;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly IWornGear _gear;
    private readonly PowerAwardService _power;
    private readonly PlayerUpdateReplicator _updates;

    public WorldAdminInventoryService(
        WorldSimulation simulation,
        OutboundTickBuffer outbound,
        WorldTables tables,
        GroundLootService groundLoot,
        IAdminTargets targets,
        IWorldClock clock,
        ICharacterChanges characters,
        IWornGear gear,
        PowerAwardService power,
        PlayerUpdateReplicator updates)
    {
        _simulation = simulation;
        _outbound = outbound;
        _tables = tables;
        _groundLoot = groundLoot;
        _targets = targets;
        _clock = clock;
        _characters = characters;
        _gear = gear;
        _power = power;
        _updates = updates;
    }

    public WorldAdminOutcome GiveItemLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
                Vector2 pos = _simulation.Entities.GetTransform(target.Entity).Position;
                ItemSlot drop = new(item.Id, overflow + Math.Max(0, remaining), 0UL, item.MaxDurability);
                _groundLoot.Spawn(pos, in drop);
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
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        long delta = req.IntArg0;
        EconomyOutcome econ = delta >= 0L
            ? target.Wallet.TryCredit(kind, delta, CurrencyReason.Admin, _clock.CurrentTick)
            : target.Wallet.TrySpend(kind, -delta, CurrencyReason.Admin, _clock.CurrentTick);
        if (!econ.IsOk)
        {
            return WorldAdminOutcome.Failed(OpStatus.Conflict);
        }

        target.IsPersistenceDirty = true;
        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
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
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
            if (slot.IsEmpty || !_tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) || def.MaxDurability <= 0f)
            {
                continue;
            }

            float max = ItemEnhancementPolicy.GetEffectiveMaxDurability(_tables.ItemRules, def, slot.UpgradeLevel);
            if (slot.Durability < max)
            {
                inv.SetSlot(i, slot with { Durability = max });
                repairedCount++;
            }
        }

        if (repairedCount > 0)
        {
            this.StageAdminSlotDiffsLocked(target, before);
            _gear.RecomputeDerivedStats(target);
            _updates.StageStats(target, leveledUp: false);
        }

        return new WorldAdminOutcome(OpStatus.Ok, target.SourceCharacter.Name, repairedCount.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome EnchantHeldLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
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
            _tables.ItemRules.Enchantments.TryGet(numericEnchantId, out EnchantDefinition? byId))
        {
            matched = byId;
        }
        else
        {
            ReadOnlySpan<EnchantDefinition> allEnchants = _tables.ItemRules.Enchantments.All;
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
        _gear.RecomputeDerivedStats(target);
        _updates.StageStats(target, leveledUp: false);
        _gear.BroadcastEquipment(target);

        return new WorldAdminOutcome(OpStatus.Ok, matched.Code, rank.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome AddXpLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        ulong amount = (ulong)Math.Clamp(req.IntArg0, 1L, long.MaxValue);
        _power.Grant(target, amount);
        return new WorldAdminOutcome(
            OpStatus.Ok,
            amount.ToString(CultureInfo.InvariantCulture),
            target.SourceCharacter.Name,
            target.Power.ToString(CultureInfo.InvariantCulture));
    }

    public WorldAdminOutcome SetLevelLocked(WorldAdminRequest req)
    {
        PlayerState? target = _targets.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return WorldAdminOutcome.Failed(OpStatus.NotFound);
        }

        ulong desired = (ulong)Math.Clamp(req.IntArg0, 1L, long.MaxValue);
        bool powerChanged = target.Power != desired;
        target.Power = desired;
        (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(target);
        _gear.RecomputeDerivedStats(target);
        VitalPools.AddGrowth(_simulation, target, previousMax);
        target.IsStatsDirty = true;
        _characters.MarkDirty(target, inventoryChanged: false);
        if (powerChanged)
        {
            _power.StageLevelChange(target);
        }
        _gear.BroadcastEquipment(target);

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
            _tables.ItemRules.ItemCatalog.TryGet(numericId, out entry))
        {
            return true;
        }

        if (_tables.ItemRules.ItemCatalog.TryGetByCode(trimmed, out entry))
        {
            return true;
        }

        ReadOnlySpan<ItemCatalogEntry> all = _tables.ItemRules.ItemCatalog.All;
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
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, (ushort)i, after[i]));
                changed = true;
            }
        }

        if (changed)
        {
            _characters.MarkDirty(state, inventoryChanged: true);
        }
    }
}

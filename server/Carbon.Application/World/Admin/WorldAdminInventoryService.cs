// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Replication;
using Carbon.Simulation.World;
using System;
using System.Globalization;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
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
    private readonly AdminBagChanges _changes;
    private readonly BagReplicator _replicator;
    private readonly WorldTables _tables;
    private readonly AdminTargets _targets;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly IWornGear _gear;
    private readonly PowerAwardService _power;
    private readonly PlayerUpdateReplicator _updates;

    public WorldAdminInventoryService(
        WorldSimulation simulation,
        BagReplicator replicator,
        AdminBagChanges changes,
        WorldTables tables,
        AdminTargets targets,
        IWorldClock clock,
        ICharacterChanges characters,
        IWornGear gear,
        PowerAwardService power,
        PlayerUpdateReplicator updates)
    {
        _simulation = simulation;
        _replicator = replicator;
        _changes = changes;
        _tables = tables;
        _targets = targets;
        _clock = clock;
        _characters = characters;
        _gear = gear;
        _power = power;
        _updates = updates;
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
        _replicator.StageWallet(target);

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
            _changes.StageLocked(target, before);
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

        _changes.StageLocked(target, before);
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
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Water;
using Carbon.Combat.Statuses;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.Currency;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Items.Enchanting;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Settlements;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.Spatial;
using Carbon.Simulation.World;
using Carbon.Survival.Components;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    private readonly ConcurrentQueue<PendingAdminAction> _pendingAdminActions = new();
    private readonly List<ulong> _killScratch = new(64);
    private string[]? _worldIds;

    /// <summary>Gets the world outbound sink so <see cref="WorldDirectory"/> can dispatch admin transfer packets outside locks.</summary>
    internal IWorldOutboundSink OutboundSink => _outboundSink;

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds ??= [this.WorldId];

    /// <inheritdoc/>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null)
    {
        lock (_gate)
        {
            return _environment.Snapshot(_currentTick);
        }
    }

    /// <inheritdoc/>
    public ValueTask<AdminWorldOutcome> SubmitAdminActionAsync(
        AdminWorldRequest request,
        string? worldId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ct.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<AdminWorldOutcome>(ct);
        }

        if (!string.IsNullOrWhiteSpace(worldId) && !string.Equals(worldId.Trim(), this.WorldId, StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(AdminWorldOutcome.Failed(OpStatus.NotFound, worldId));
        }

        if (request.Kind == AdminWorldActionKind.LocatePoi)
        {
            return ValueTask.FromResult(this.ExecuteLocatePoiOffLock(request));
        }

        PendingAdminAction pending = new(request);
        _pendingAdminActions.Enqueue(pending);
        return ct.CanBeCanceled
            ? new ValueTask<AdminWorldOutcome>(pending.Completion.Task.WaitAsync(ct))
            : new ValueTask<AdminWorldOutcome>(pending.Completion.Task);
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitAdminWorldTransferAsync(
        ulong connectionId,
        string targetWorldId,
        Vector2? destinationWorldPosition = null,
        CancellationToken ct = default) =>
        ValueTask.FromResult(WorldTransferOutcome.Failed(OpStatus.NotFound));

    private void FailPendingAdminActions()
    {
        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            _ = pending.Completion.TrySetResult(AdminWorldOutcome.Failed(OpStatus.Conflict));
        }
    }

    private void DrainAdminActionsLocked()
    {
        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            AdminWorldOutcome outcome = this.ExecuteAdminActionLocked(pending.Request);
            _ = pending.Completion.TrySetResult(outcome);
        }
    }

    private AdminWorldOutcome ExecuteAdminActionLocked(AdminWorldRequest req)
    {
        return req.Kind switch
        {
            AdminWorldActionKind.QueryPosition => this.ExecQueryPositionLocked(req),
            AdminWorldActionKind.TeleportToCoords => this.ExecTeleportCoordsLocked(req),
            AdminWorldActionKind.TeleportToPlayer => this.ExecTeleportPlayerLocked(req),
            AdminWorldActionKind.TeleportToSpawn => this.ExecTeleportSpawnLocked(req),
            AdminWorldActionKind.GiveItem => this.ExecGiveItemLocked(req),
            AdminWorldActionKind.ClearInventory => this.ExecClearInventoryLocked(req),
            AdminWorldActionKind.ModifyGold => this.ExecModifyCurrencyLocked(req, CurrencyKind.Gold),
            AdminWorldActionKind.ModifyDiamond => this.ExecModifyCurrencyLocked(req, CurrencyKind.Diamond),
            AdminWorldActionKind.RepairAll => this.ExecRepairAllLocked(req),
            AdminWorldActionKind.EnchantHeldItem => this.ExecEnchantHeldLocked(req),
            AdminWorldActionKind.SummonCreature => this.ExecSummonCreatureLocked(req),
            AdminWorldActionKind.KillTarget => this.ExecKillTargetLocked(req),
            AdminWorldActionKind.HealPlayer => this.ExecHealPlayerLocked(req),
            AdminWorldActionKind.FeedPlayer => this.ExecFeedPlayerLocked(req),
            AdminWorldActionKind.ApplyStatusEffect => this.ExecApplyStatusEffectLocked(req),
            AdminWorldActionKind.ClearStatusEffects => this.ExecClearStatusEffectsLocked(req),
            AdminWorldActionKind.AddExperience => this.ExecAddXpLocked(req),
            AdminWorldActionKind.SetLevel => this.ExecSetLevelLocked(req),
            AdminWorldActionKind.ToggleGodMode => this.ExecToggleGodModeLocked(req),
            AdminWorldActionKind.SetTime => this.ExecSetTimeLocked(req),
            AdminWorldActionKind.AddTime => this.ExecAddTimeLocked(req),
            AdminWorldActionKind.FreezeTime => this.ExecFreezeTimeLocked(req),
            AdminWorldActionKind.QueryTime => this.ExecQueryTimeLocked(),
            AdminWorldActionKind.SetWeather => this.ExecSetWeatherLocked(req),
            AdminWorldActionKind.LocatePoi => this.ExecLocatePoiLocked(req),
            _ => AdminWorldOutcome.Failed(OpStatus.Invalid),
        };
    }

    private PlayerState? ResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId)
    {
        ulong id = targetConnId != 0UL ? targetConnId : actorConnId;
        if (id != 0UL && _players.TryGetByConnection(id, out PlayerState? state) && _simulation.Entities.HasTransform(state.Entity))
        {
            return state;
        }

        return null;
    }

    private AdminWorldOutcome ExecQueryPositionLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 pos = _simulation.Entities.GetTransform(target.Entity).Position;
        int tileX = (int)MathF.Floor(pos.X / this.TileSize);
        int tileY = (int)MathF.Floor(pos.Y / this.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            this.WorldId,
            tileX.ToString(CultureInfo.InvariantCulture),
            tileY.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecTeleportCoordsLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        float worldX = (req.FloatArg0 + 0.5f) * this.TileSize;
        float worldY = (req.FloatArg1 + 0.5f) * this.TileSize;
        this.TeleportPlayerLocked(target, new Vector2(worldX, worldY));
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            MathF.Floor(req.FloatArg0).ToString(CultureInfo.InvariantCulture),
            MathF.Floor(req.FloatArg1).ToString(CultureInfo.InvariantCulture),
            this.WorldId);
    }

    private AdminWorldOutcome ExecTeleportPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? mover = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        PlayerState? anchor = this.ResolveTargetPlayerLocked((ulong)req.IntArg0, 0UL);
        if (mover is null || anchor is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 dest = _simulation.Entities.GetTransform(anchor.Entity).Position;
        this.TeleportPlayerLocked(mover, dest);
        int tx = (int)MathF.Floor(dest.X / this.TileSize);
        int ty = (int)MathF.Floor(dest.Y / this.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            mover.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            this.WorldId);
    }

    private AdminWorldOutcome ExecTeleportSpawnLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        Vector2 spawn = _chunkWorld.SpawnWorldPosition;
        this.TeleportPlayerLocked(target, spawn);
        int tx = (int)MathF.Floor(spawn.X / this.TileSize);
        int ty = (int)MathF.Floor(spawn.Y / this.TileSize);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            tx.ToString(CultureInfo.InvariantCulture),
            ty.ToString(CultureInfo.InvariantCulture),
            this.WorldId);
    }

    private void TeleportPlayerLocked(PlayerState target, Vector2 destWorldPos)
    {
        _simulation.EnqueueCommand(SimulationCommand.Teleport(target.Entity, destWorldPos));
        if (_simulation.Entities.HasVelocity(target.Entity))
        {
            _simulation.Entities.SetVelocity(target.Entity, new Velocity2D(0f, 0f, 5f));
        }

        _chunkWorld.UpdateAroundPosition(destWorldPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: target.Session.ConnectionId);
        _settlements.PopulateAround(destWorldPos, radius: 2);
        this.MarkCharacterDirtyLocked(target, inventoryChanged: false);
    }

    private AdminWorldOutcome ExecGiveItemLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (!this.TryResolveItemEntryLocked(req.StringArg0, out ItemCatalogEntry? item) || item is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.Invalid, req.StringArg0);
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
                this.SpawnGroundLootLocked(pos, in drop);
                break;
            }
        }

        this.StageAdminSlotDiffsLocked(target, before);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            item.Code,
            totalCount.ToString(CultureInfo.InvariantCulture));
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
            _itemRules.ItemCatalog.TryGet(numericId, out entry))
        {
            return true;
        }

        if (_itemRules.ItemCatalog.TryGetByCode(trimmed, out entry))
        {
            return true;
        }

        ReadOnlySpan<ItemCatalogEntry> all = _itemRules.ItemCatalog.All;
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

    private AdminWorldOutcome ExecClearInventoryLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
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
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name, clearedSlots.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecModifyCurrencyLocked(AdminWorldRequest req, CurrencyKind kind)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        long delta = req.IntArg0;
        EconomyOutcome econ = delta >= 0L
            ? target.Wallet.TryCredit(kind, delta, CurrencyReason.Admin, _currentTick)
            : target.Wallet.TrySpend(kind, -delta, CurrencyReason.Admin, _currentTick);
        if (!econ.IsOk)
        {
            return AdminWorldOutcome.Failed(OpStatus.Conflict);
        }

        target.IsPersistenceDirty = true;
        _outbound.Pending.WalletSyncs.Add(new OutboundWalletSync(
            target.Session.ConnectionId,
            target.Wallet.Gold,
            target.Wallet.Diamonds,
            target.Wallet.Sequence));

        long newBalance = kind == CurrencyKind.Gold ? target.Wallet.Gold : target.Wallet.Diamonds;
        return new AdminWorldOutcome(
            OpStatus.Ok,
            target.SourceCharacter.Name,
            delta.ToString(CultureInfo.InvariantCulture),
            newBalance.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecRepairAllLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);

        int repairedCount = 0;
        for (int i = 0; i < inv.Capacity; i++)
        {
            ItemSlot slot = inv.GetSlot(i);
            if (!slot.IsEmpty && _itemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) && def.MaxDurability > 0f && slot.Durability < def.MaxDurability)
            {
                inv.SetSlot(i, slot with { Durability = def.MaxDurability });
                repairedCount++;
            }
        }

        if (repairedCount > 0)
        {
            this.StageAdminSlotDiffsLocked(target, before);
            this.RecomputeDerivedStatsLocked(target);
            this.EnqueueStatsSyncLocked(target, leveledUp: false);
        }

        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name, repairedCount.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecEnchantHeldLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        int slotIdx = target.Session.SelectedHotbarSlot;
        if (slotIdx < 0 || slotIdx >= target.Inventory.Capacity)
        {
            return AdminWorldOutcome.Failed(OpStatus.Conflict);
        }

        ItemSlot held = target.Inventory.GetSlot(slotIdx);
        if (held.IsEmpty)
        {
            return AdminWorldOutcome.Failed(OpStatus.Conflict);
        }

        EnchantDefinition? matched = null;
        string query = req.StringArg0.Trim();
        if (byte.TryParse(query, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte numericEnchantId) &&
            _itemRules.Enchantments.TryGet(numericEnchantId, out EnchantDefinition? byId))
        {
            matched = byId;
        }
        else
        {
            ReadOnlySpan<EnchantDefinition> allEnchants = _itemRules.Enchantments.All;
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
            return AdminWorldOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        byte rank = (byte)Math.Clamp(req.IntArg0 <= 0L ? matched.MaxRank : req.IntArg0, 1L, matched.MaxRank);
        if (held.Enchantments.Contains(matched.Id) ||
            !held.Enchantments.TryAppend(new EnchantLine(matched.Id, rank), out ItemEnchantments updatedEnchants))
        {
            return AdminWorldOutcome.Failed(OpStatus.Conflict);
        }

        InventoryContainer inv = target.Inventory;
        Span<ItemSlot> before = stackalloc ItemSlot[inv.Slots.Length];
        inv.Slots.CopyTo(before);
        inv.SetSlot(slotIdx, held with { Enchantments = updatedEnchants });

        this.StageAdminSlotDiffsLocked(target, before);
        this.RecomputeDerivedStatsLocked(target);
        this.EnqueueStatsSyncLocked(target, leveledUp: false);
        this.EnqueueEquipmentBroadcastLocked(target, _simulation.Entities.GetTransform(target.Entity).Position);

        return new AdminWorldOutcome(OpStatus.Ok, matched.Code, rank.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecSummonCreatureLocked(AdminWorldRequest req)
    {
        string monsterId = req.StringArg0.Trim();
        if (string.IsNullOrEmpty(monsterId))
        {
            return AdminWorldOutcome.Failed(OpStatus.Invalid);
        }

        if (!_creatureCatalog.TryGetIndex(monsterId, out ushort monsterIdx))
        {
            bool found = false;
            ReadOnlySpan<MonsterDefinition> defs = _creatureCatalog.Definitions;
            for (int i = 0; i < defs.Length; i++)
            {
                if (string.Equals(defs[i].Id, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    monsterIdx = (ushort)i;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                return AdminWorldOutcome.Failed(OpStatus.Invalid, monsterId);
            }
        }

        int count = (int)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 20L);
        PlayerState? anchor = this.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
        Vector2 center = anchor is not null
            ? _simulation.Entities.GetTransform(anchor.Entity).Position
            : _chunkWorld.SpawnWorldPosition;

        MonsterDefinition def = _creatureCatalog.GetDefinition(monsterIdx);
        float originDist = Vector2.Distance(center, _chunkWorld.SpawnWorldPosition);
        bool isNight = _creatures.Spawner.IsNight;
        ScaledMonsterStats baseStats = _creatures.Spawner.Scaling.Compute(originDist, isNight, def);
        MonsterRank rank = def.IsBoss ? MonsterRank.Boss : (def.IsElite ? MonsterRank.Elite : MonsterRank.Normal);
        ScaledMonsterStats stats = MonsterRankPolicy.ApplyRank(_creatures.Spawner.Ranks, in baseStats, rank);
        CellCoord cell = _creatures.Spawner.GetCell(center);

        float spread = this.TileSize * 2f;
        for (int i = 0; i < count; i++)
        {
            float angle = MathF.Tau * i / Math.Max(1, count);
            Vector2 pos = count == 1 ? center + new Vector2(this.TileSize, 0f) : center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * spread);
            _ = MonsterFactory.Spawn(
                _simulation,
                _creatureCatalog,
                monsterIdx,
                pos,
                in stats,
                MonsterLayer,
                PlayerLayer,
                cell,
                rank);
        }

        return new AdminWorldOutcome(OpStatus.Ok, count.ToString(CultureInfo.InvariantCulture), def.Id);
    }

    private AdminWorldOutcome ExecKillTargetLocked(AdminWorldRequest req)
    {
        if (string.Equals(req.StringArg0, "monsters", StringComparison.OrdinalIgnoreCase))
        {
            int killed = 0;
            _killScratch.Clear();
            foreach (KeyValuePair<ulong, NpcActorMeta> kvp in _actorsByNetworkId)
            {
                if (kvp.Value.Kind == EntityKind.Monster)
                {
                    _killScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _killScratch.Count; i++)
            {
                ulong netId = _killScratch[i];
                if (_simulation.TryGetEntityByNetworkId(netId, out Entity monster) && _simulation.Entities.IsAlive(monster))
                {
                    Vector2 pos = _simulation.Entities.HasTransform(monster) ? _simulation.Entities.GetTransform(monster).Position : Vector2.Zero;
                    this.QueueCombatHitLocked(pos, 0UL, netId, 999999f, 0f, false, true);
                    _simulation.DespawnEntity(monster);
                    killed++;
                }

                _ = _actorsByNetworkId.Remove(netId);
            }

            return new AdminWorldOutcome(OpStatus.Ok, killed.ToString(CultureInfo.InvariantCulture), "monsters");
        }

        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        target.IsGodMode = false;
        Vector2 deathPos = _simulation.Entities.GetTransform(target.Entity).Position;
        this.KillPlayerLocked(target, 0UL, deathPos, DeathCause.Unknown);
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    private AdminWorldOutcome ExecHealPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (target.IsDead)
        {
            this.RespawnLocked(target, teleportToSanctuary: false);
        }
        else
        {
            _simulation.Entities.SetHealth(target.Entity, new HealthComponent(target.Stats.MaxHealth, target.Stats.MaxHealth));
            _simulation.MarkDirty(target.Entity, EntityDirtyMask.Health);
            target.RefillVitals();
            OxygenService.RefillBreath(target);
            target.IsStatsDirty = true;
            this.MarkCharacterDirtyLocked(target, inventoryChanged: false);
        }

        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    private AdminWorldOutcome ExecFeedPlayerLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (_simulation.Entities.HasComponent<NeedsComponent>(target.Entity))
        {
            ref NeedsComponent needs = ref _simulation.Entities.GetComponent<NeedsComponent>(target.Entity);
            needs.Food = needs.FoodMax;
            needs.Rest = needs.RestMax;
            needs.Malnutrition = 0f;
            needs.StarvationTimer = 0f;
            needs.Hunger = HungerState.Fed;
            needs.Fatigue = RestState.Rested;
        }

        target.IsStatsDirty = true;
        this.MarkCharacterDirtyLocked(target, inventoryChanged: false);
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    private AdminWorldOutcome ExecApplyStatusEffectLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null || target.IsDead)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        if (!_statusEffects.Catalog.TryGetByKey(req.StringArg0.Trim(), out StatusEffectDefinition def))
        {
            return AdminWorldOutcome.Failed(OpStatus.Invalid, req.StringArg0);
        }

        float duration = req.FloatArg0 > 0f ? Math.Clamp(req.FloatArg0, 1f, 3600f) : 30f;
        byte level = (byte)Math.Clamp(req.IntArg0 <= 0L ? 1L : req.IntArg0, 1L, 10L);
        _ = _statusEffects.Apply(target.Entity, def, Entity.Null, StatusSource.None, 0, duration, level: level);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name, def.Key, duration.ToString("0", CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecClearStatusEffectsLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        _statusEffects.Clear(target.Entity);
        target.StatusSyncedVersion = uint.MaxValue;
        target.IsPersistenceDirty = true;
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name);
    }

    private AdminWorldOutcome ExecAddXpLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        uint amount = (uint)Math.Clamp(req.IntArg0, 1L, int.MaxValue);
        this.GrantExperienceLocked(target, amount, out _);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            amount.ToString(CultureInfo.InvariantCulture),
            target.SourceCharacter.Name,
            target.Level.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecSetLevelLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        ushort desired = (ushort)Math.Clamp(req.IntArg0, 1L, _progressionService.Config.MaxLevel);
        target.Level = desired;
        target.Experience = 0U;
        (float Health, float Mana, float Stamina) previousMax = VitalPools.Capture(target);
        this.RecomputeDerivedStatsLocked(target);
        VitalPools.AddGrowth(_simulation, target, previousMax);
        target.IsStatsDirty = true;
        this.MarkCharacterDirtyLocked(target, inventoryChanged: false);
        if (_simulation.Entities.HasTransform(target.Entity))
        {
            this.EnqueueEquipmentBroadcastLocked(target, _simulation.Entities.GetTransform(target.Entity).Position);
        }

        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name, desired.ToString(CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecToggleGodModeLocked(AdminWorldRequest req)
    {
        PlayerState? target = this.ResolveTargetPlayerLocked(req.TargetConnectionId, req.ActorConnectionId);
        if (target is null)
        {
            return AdminWorldOutcome.Failed(OpStatus.NotFound);
        }

        target.IsGodMode = req.IntArg0 < 0L ? !target.IsGodMode : req.BoolArg;
        return new AdminWorldOutcome(OpStatus.Ok, target.SourceCharacter.Name, Flag: target.IsGodMode);
    }

    private AdminWorldOutcome ExecSetTimeLocked(AdminWorldRequest req)
    {
        _environment.SetTimeOfDayHours(req.FloatArg0, _currentTick, this.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _environment.ComputeTimeOfDayHours(_currentTick, this.TickRate);
        return new AdminWorldOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecAddTimeLocked(AdminWorldRequest req)
    {
        _environment.AddTimeTicks(req.IntArg0, this.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _environment.ComputeTimeOfDayHours(_currentTick, this.TickRate);
        return new AdminWorldOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture));
    }

    private AdminWorldOutcome ExecFreezeTimeLocked(AdminWorldRequest req)
    {
        _environment.SetFreeze(req.BoolArg, _currentTick, this.TickRate);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        float hour = _environment.ComputeTimeOfDayHours(_currentTick, this.TickRate);
        return new AdminWorldOutcome(OpStatus.Ok, hour.ToString("0.0", CultureInfo.InvariantCulture), Flag: _environment.IsTimeFrozen);
    }

    private AdminWorldOutcome ExecQueryTimeLocked()
    {
        float hour = _environment.ComputeTimeOfDayHours(_currentTick, this.TickRate);
        return new AdminWorldOutcome(
            OpStatus.Ok,
            hour.ToString("0.0", CultureInfo.InvariantCulture),
            _environment.Weather.ToString().ToLowerInvariant(),
            Flag: _environment.IsTimeFrozen);
    }

    private AdminWorldOutcome ExecSetWeatherLocked(AdminWorldRequest req)
    {
        _environment.SetWeather(req.Weather);
        this.QueueEnvironmentSyncForAllPlayersLocked();
        return new AdminWorldOutcome(OpStatus.Ok, req.Weather.ToString().ToLowerInvariant());
    }

    private AdminWorldOutcome ExecuteLocatePoiOffLock(AdminWorldRequest req)
    {
        if (_generator is not ProceduralWorldGenerator procGen)
        {
            return AdminWorldOutcome.Failed(OpStatus.Forbidden);
        }

        int fromX;
        int fromY;
        lock (_gate)
        {
            PlayerState? anchor = this.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
            (fromX, fromY) = anchor is not null && _simulation.Entities.HasTransform(anchor.Entity)
                ? ((int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.X / this.TileSize),
                   (int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.Y / this.TileSize))
                : _chunkWorld.SpawnTile;
        }

        return LocateTargetOffLock(procGen, req.StringArg0, fromX, fromY);
    }

    private AdminWorldOutcome ExecLocatePoiLocked(AdminWorldRequest req)
    {
        if (_generator is not ProceduralWorldGenerator procGen)
        {
            return AdminWorldOutcome.Failed(OpStatus.Forbidden);
        }

        PlayerState? anchor = this.ResolveTargetPlayerLocked(req.ActorConnectionId, 0UL);
        (int fromX, int fromY) = anchor is not null && _simulation.Entities.HasTransform(anchor.Entity)
            ? ((int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.X / this.TileSize),
               (int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.Y / this.TileSize))
            : _chunkWorld.SpawnTile;

        return LocateTargetOffLock(procGen, req.StringArg0, fromX, fromY);
    }

    private static AdminWorldOutcome LocateTargetOffLock(ProceduralWorldGenerator procGen, string rawTarget, int fromX, int fromY)
    {
        string target = rawTarget.Trim();
        if (Enum.TryParse(target, ignoreCase: true, out PointOfInterestType poiType) &&
            Enum.IsDefined(poiType) &&
            poiType != PointOfInterestType.None)
        {
            (int X, int Y)? found = DebugSpawnResolver.FindNearestPoi(procGen, poiType, VillageBuildingRole.Stall, inside: false, (fromX, fromY));
            if (found is { } coords)
            {
                int dx = coords.X - fromX;
                int dy = coords.Y - fromY;
                int distanceTiles = (int)MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy)));
                return new AdminWorldOutcome(
                    OpStatus.Ok,
                    poiType.ToString(),
                    coords.X.ToString(CultureInfo.InvariantCulture),
                    coords.Y.ToString(CultureInfo.InvariantCulture),
                    distanceTiles.ToString(CultureInfo.InvariantCulture));
            }

            return AdminWorldOutcome.Failed(OpStatus.NotFound, target);
        }

        if (Enum.TryParse(target, ignoreCase: true, out BiomeType biome) && Enum.IsDefined(biome))
        {
            if (BiomeLocator.TryFind(procGen, biome, fromX, fromY, DebugSpawnResolver.BiomeSearchRadius, out int bx, out int by))
            {
                int dx = bx - fromX;
                int dy = by - fromY;
                int distanceTiles = (int)MathF.Round(MathF.Sqrt((dx * dx) + (dy * dy)));
                return new AdminWorldOutcome(
                    OpStatus.Ok,
                    biome.ToString(),
                    bx.ToString(CultureInfo.InvariantCulture),
                    by.ToString(CultureInfo.InvariantCulture),
                    distanceTiles.ToString(CultureInfo.InvariantCulture));
            }

            return AdminWorldOutcome.Failed(OpStatus.NotFound, target);
        }

        return AdminWorldOutcome.Failed(OpStatus.Invalid, target);
    }

    private void QueueEnvironmentSyncForAllPlayersLocked()
    {
        WorldEnvironmentSnapshot snapshot = _environment.Snapshot(_currentTick);
        foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
        {
            _outbound.Pending.EnvironmentSyncs.Add((kvp.Key, snapshot));
        }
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
            this.MarkCharacterDirtyLocked(state, inventoryChanged: true);
        }
    }

    private sealed class PendingAdminAction(AdminWorldRequest request)
    {
        public AdminWorldRequest Request { get; } = request;
        public TaskCompletionSource<AdminWorldOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

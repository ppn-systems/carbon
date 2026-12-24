// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Hydrology;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Components;
using System;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.Application.World.Creative;

/// <summary>Creative mode (ADR-078): who may use it, what it changes on a player, the item catalog and flight.</summary>
internal sealed class CreativeModeService : IGameModes
{
    private const int StackCooldownCap = 32;
    private const int StackRecipientCap = 64;

    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _mutationSlotScratch = new(8);
    private readonly List<CooldownEntry> _immediateCooldownScratch = new(16);
    private readonly List<ulong> _recipientScratch = new(64);
    private bool _singleplayerMode;
    private GameMode _singleplayerDefaultGameMode = GameMode.Survival;
    private ISingleplayerCheatsOverride? _singleplayerCheatsOverride;
    private IConnectionRoleTracker? _roleTracker;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly Func<ItemRules> _itemRules;
    private readonly PlayerTradeService _playerTrade;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _outboundSink;
    private readonly PlayerStatsSnapshotBuilder _statsSnapshots;
    private readonly WorldCodexCoordinator _codex;
    private readonly CharacterProgressionService _progression;
    private readonly float _entityRadius;
    private readonly uint _playerLayer;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly ICreativeMarks _marks;
    private readonly IWornGear _gear;
    private readonly ISlotSender _slots;
    private readonly INearbyViewers _viewers;

    public CreativeModeService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        Func<ItemRules> itemRules,
        PlayerTradeService playerTrade,
        OutboundTickBuffer outbound,
        IWorldOutboundSink outboundSink,
        PlayerStatsSnapshotBuilder statsSnapshots,
        WorldCodexCoordinator codex,
        CharacterProgressionService progression,
        float entityRadius,
        uint playerLayer,
        IWorldClock clock,
        ICharacterChanges characters,
        ICreativeMarks marks,
        IWornGear gear,
        ISlotSender slots,
        INearbyViewers viewers)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _itemRules = itemRules;
        _playerTrade = playerTrade;
        _outbound = outbound;
        _outboundSink = outboundSink;
        _statsSnapshots = statsSnapshots;
        _codex = codex;
        _progression = progression;
        _entityRadius = entityRadius;
        _playerLayer = playerLayer;
        _clock = clock;
        _characters = characters;
        _marks = marks;
        _gear = gear;
        _slots = slots;
        _viewers = viewers;
    }

    /// <summary>
    /// Binds singleplayer cheat-lock and multiplayer RBAC policy collaborators used to authorize Creative Mode (ADR-078).
    /// </summary>
    public void ConfigureAccessPolicy(
        bool singleplayerMode,
        GameMode singleplayerDefaultGameMode,
        ISingleplayerCheatsOverride? cheatsOverride,
        IConnectionRoleTracker? roleTracker)
    {
        lock (_gate)
        {
            _singleplayerMode = singleplayerMode;
            _singleplayerDefaultGameMode = singleplayerDefaultGameMode;
            _singleplayerCheatsOverride = cheatsOverride;
            _roleTracker = roleTracker;
        }
    }

    /// <summary>Applies the singleplayer cheat lock and default game mode to everyone in this world.</summary>
    public OpStatus EnforceSingleplayerGameModePolicy(bool allowCheats, GameMode defaultMode, GameMode? requestedMode = null)
    {
        lock (_gate)
        {
            _singleplayerDefaultGameMode = defaultMode;
            if (!allowCheats)
            {
                if (requestedMode.HasValue && requestedMode.Value != defaultMode)
                {
                    return OpStatus.Forbidden;
                }

                bool forceCreative = defaultMode == GameMode.Creative;
                foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
                {
                    PlayerState state = kvp.Value;
                    this.ApplyCreativeStateLocked(state, forceCreative, flying: forceCreative && state.IsCreativeFlying);
                }

                return OpStatus.Ok;
            }

            if (requestedMode.HasValue)
            {
                bool targetCreative = requestedMode.Value == GameMode.Creative;
                foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
                {
                    this.ApplyCreativeStateLocked(kvp.Value, targetCreative, flying: false);
                }
            }

            return OpStatus.Ok;
        }
    }

    void IGameModes.SetCreative(PlayerState state, bool creative) => this.SetPlayerCreativeModeLocked(state, creative);

    public void SetPlayerCreativeModeLocked(PlayerState state, bool creative)
    {
        bool flying = creative && state.IsCreativeFlying;
        this.ApplyCreativeStateLocked(state, creative, flying);
    }

    public void EnforceEntryGameModeLocked(ulong connectionId, PlayerState state)
    {
        CharacterTraits saved = state.SourceCharacter.Flags;
        bool creative;
        bool flying;

        if (_singleplayerMode)
        {
            bool allowCheats = _singleplayerCheatsOverride?.IsSingleplayerAllowCheatsEnabled ?? false;
            if (!allowCheats)
            {
                creative = _singleplayerDefaultGameMode == GameMode.Creative;
                flying = creative && (saved & CharacterTraits.CreativeFlying) != 0;
            }
            else if ((saved & CharacterTraits.StarterLoadoutGranted) == 0 && _singleplayerDefaultGameMode == GameMode.Creative)
            {
                creative = true;
                flying = false;
            }
            else
            {
                creative = (saved & CharacterTraits.CreativeMode) != 0;
                flying = creative && (saved & CharacterTraits.CreativeFlying) != 0;
            }
        }
        else if (_roleTracker is not null &&
                 !_roleTracker.ResolveConnectionRole(connectionId).HasPermission(CommandPermissions.GameMode))
        {
            creative = false;
            flying = false;
        }
        else
        {
            creative = (saved & CharacterTraits.CreativeMode) != 0;
            flying = creative && (saved & CharacterTraits.CreativeFlying) != 0;
        }

        this.ApplyCreativeStateLocked(state, creative, flying);
    }

    private void ApplyCreativeStateLocked(PlayerState state, bool creative, bool flying)
    {
        bool wasCreative = state.IsCreative;
        bool effectiveFlying = creative && flying;
        CharacterTraits nextFlags = state.SourceCharacter.Flags;
        nextFlags = creative ? (nextFlags | CharacterTraits.CreativeMode) : (nextFlags & ~CharacterTraits.CreativeMode);
        nextFlags = effectiveFlying ? (nextFlags | CharacterTraits.CreativeFlying) : (nextFlags & ~CharacterTraits.CreativeFlying);

        if (nextFlags != state.SourceCharacter.Flags)
        {
            state.SourceCharacter = state.SourceCharacter with { Flags = nextFlags };
            _characters.MarkDirty(state, inventoryChanged: false);
        }

        if (creative)
        {
            _simulation.Entities.SetComponent(state.Entity, new CreativeModeComponent(effectiveFlying));
            if (_simulation.Entities.HasHealth(state.Entity) && !state.IsDead)
            {
                HealthComponent hp = _simulation.Entities.GetHealth(state.Entity);
                if (hp.Current < hp.Max)
                {
                    _simulation.Entities.SetHealth(state.Entity, new HealthComponent(hp.Max, hp.Max));
                    _simulation.MarkDirty(state.Entity, EntityDirtyMask.Health);
                }
            }

            state.RefillVitals();
            if (_simulation.Entities.HasComponent<NeedsComponent>(state.Entity))
            {
                ref NeedsComponent needs = ref _simulation.Entities.GetComponent<NeedsComponent>(state.Entity);
                needs.Food = needs.FoodMax;
                needs.Rest = needs.RestMax;
            }

            OxygenService.RefillBreath(state);
            if (effectiveFlying)
            {
                state.WaterTier = WaterDepthTier.Dry;
                state.SwimState = SwimState.Walking;
            }
        }
        else if (_simulation.Entities.HasComponent<CreativeModeComponent>(state.Entity))
        {
            _ = _simulation.Entities.RemoveComponent<CreativeModeComponent>(state.Entity);
        }

        Collider2D baseCollider = _simulation.Entities.HasCollider(state.Entity)
            ? _simulation.Entities.GetCollider(state.Entity) with { Mask = uint.MaxValue }
            : new Collider2D(ColliderKind.Circle, _entityRadius, default, false, _playerLayer, uint.MaxValue);
        Collider2D targetCollider = effectiveFlying
            ? CreativeColliders.AsNoClip(baseCollider)
            : SwimmingColliders.AsSwimmer(baseCollider);
        _simulation.Entities.SetCollider(state.Entity, targetCollider);

        JumpComponent jump = _simulation.Entities.TryGetComponent(state.Entity, out JumpComponent existingJump)
            ? existingJump
            : default;
        if (effectiveFlying)
        {
            if (jump.IsAirborne ||
                MathF.Abs(jump.VisualHeight - CreativeColliders.FlightVisualHeight) >= 0.01f ||
                MathF.Abs(jump.PreviousVisualHeight - CreativeColliders.FlightVisualHeight) >= 0.01f)
            {
                float currentH = jump.IsAirborne && jump.DurationSeconds > 0f
                    ? Carbon.Simulation.ECS.Systems.JumpSystem.EvaluateArcHeight(jump.ElapsedSeconds / jump.DurationSeconds, jump.PeakHeight)
                    : jump.VisualHeight;
                jump.ElapsedSeconds = 0f;
                jump.PreviousElapsedSeconds = 0f;
                jump.DurationSeconds = 0f;
                jump.CooldownRemaining = 0f;
                jump.PreviousVisualHeight = MathF.Max(0f, currentH);
                jump.VisualHeight = CreativeColliders.FlightVisualHeight;
                _simulation.Entities.SetComponent(state.Entity, in jump);
            }
        }
        else if (!jump.IsAirborne && (jump.VisualHeight != 0f || jump.PreviousVisualHeight != 0f))
        {
            jump.PreviousVisualHeight = jump.VisualHeight;
            jump.VisualHeight = 0f;
            _simulation.Entities.SetComponent(state.Entity, in jump);
        }

        _progression.RecomputeDerivedStats(state);
        state.IsStatsDirty = true;

        _marks.SetCreative(state.SourceCharacter.Id, creative);
        if (wasCreative != creative && state.Codex.IsHydrated)
        {
            _codex.QueueStatusSyncLocked(state);
        }
    }

    /// <summary>
    /// Executes a Creative Mode inventory spawn, direct slot set, or backpack clear (ADR-078).
    /// </summary>
    public OpStatus TryCreativeSpawnItem(
        ulong connectionId,
        ushort itemId,
        ushort quantity,
        ushort targetSlot,
        CreativeInventoryOp operation)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[PlayerInventoryLayout.BagLimit]);
        EquipmentLook look = default;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[StackRecipientCap]);
        bool broadcastEquip = false;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                    state.IsDead ||
                    !state.IsCreative ||
                    _playerTrade.IsBagFrozen(connectionId))
                {
                    return OpStatus.Forbidden;
                }

                _mutationSlotScratch.Clear();
                switch (operation)
                {
                    case CreativeInventoryOp.ClearBackpack:
                        for (int i = 0; i < PlayerInventoryLayout.BagLimit; i++)
                        {
                            if (!state.Inventory.GetSlot(i).IsEmpty)
                            {
                                state.Inventory.SetSlot(i, ItemSlot.Empty);
                                _mutationSlotScratch.Add(((ushort)i, ItemSlot.Empty));
                            }
                        }
                        break;

                    case CreativeInventoryOp.SetSlot:
                        if (targetSlot >= state.Inventory.Capacity)
                        {
                            return OpStatus.Invalid;
                        }

                        if (itemId == 0 || quantity == 0)
                        {
                            if (!state.Inventory.GetSlot(targetSlot).IsEmpty)
                            {
                                state.Inventory.SetSlot(targetSlot, ItemSlot.Empty);
                                _mutationSlotScratch.Add((targetSlot, ItemSlot.Empty));
                            }
                        }
                        else
                        {
                            if (!_itemRules().Items.TryGet(itemId, out ItemArchetype? setDef))
                            {
                                return OpStatus.Invalid;
                            }

                            ItemSlot newSlot = BuildCreativeItemSlot(setDef, quantity);
                            if (!PlayerInventoryLayout.CanAcceptSlotItem(_itemRules(), targetSlot, in newSlot, ushort.MaxValue))
                            {
                                return OpStatus.Invalid;
                            }

                            state.Inventory.SetSlot(targetSlot, in newSlot);
                            _mutationSlotScratch.Add((targetSlot, newSlot));
                        }
                        break;

                    case CreativeInventoryOp.AddToBag:
                        if (itemId == 0 || !_itemRules().Items.TryGet(itemId, out ItemArchetype? addDef))
                        {
                            return OpStatus.Invalid;
                        }

                        int maxStack = Math.Max(1, addDef.MaxStackSize);
                        int remaining = Math.Clamp(quantity, 1, maxStack);
                        ItemSlot template = BuildCreativeItemSlot(addDef, 1);

                        if (maxStack > 1)
                        {
                            for (int i = 0; i < PlayerInventoryLayout.BagLimit && remaining > 0; i++)
                            {
                                ItemSlot cur = state.Inventory.GetSlot(i);
                                if (cur.IsEmpty || cur.ItemId != itemId || cur.Quantity >= maxStack)
                                {
                                    continue;
                                }

                                int add = Math.Min(remaining, maxStack - cur.Quantity);
                                ItemSlot merged = cur with { Quantity = cur.Quantity + add };
                                state.Inventory.SetSlot(i, in merged);
                                _mutationSlotScratch.Add(((ushort)i, merged));
                                remaining -= add;
                            }
                        }

                        for (int i = 0; i < PlayerInventoryLayout.BagLimit && remaining > 0; i++)
                        {
                            if (!state.Inventory.GetSlot(i).IsEmpty)
                            {
                                continue;
                            }

                            int add = Math.Min(remaining, maxStack);
                            ItemSlot placed = template with { Quantity = add };
                            state.Inventory.SetSlot(i, in placed);
                            _mutationSlotScratch.Add(((ushort)i, placed));
                            remaining -= add;
                        }
                        break;

                    default:
                        return OpStatus.Invalid;
                }

                if (_mutationSlotScratch.Count == 0)
                {
                    return OpStatus.Ok;
                }

                _characters.MarkDirty(state, inventoryChanged: true);
                _progression.RecomputeDerivedStats(state);
                state.IsStatsDirty = true;

                for (int i = 0; i < _mutationSlotScratch.Count; i++)
                {
                    ushort modifiedSlot = _mutationSlotScratch[i].SlotIndex;
                    if (modifiedSlot == state.Session.SelectedHotbarSlot || modifiedSlot >= PlayerInventoryLayout.BagLimit)
                    {
                        broadcastEquip = true;
                        break;
                    }
                }

                if (_clock.IsDrainingCommands)
                {
                    this.StageMutationSlotsLocked(connectionId);
                    if (broadcastEquip)
                    {
                        _gear.BroadcastEquipment(state);
                    }
                }
                else
                {
                    slotBuffer.CopyFrom(_mutationSlotScratch);
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: false);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    if (broadcastEquip)
                    {
                        look = EquipmentLook.Of(state, _itemRules().Enchantments);
                        this.SnapshotNearbyRecipientsLocked(state, ref recipientBuffer);
                    }

                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                _slots.SendSlots(connectionId, slotBuffer.Items);
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldownBuffer.Items);
                if (broadcastEquip && recipientBuffer.Count > 0)
                {
                    look.SendTo(_outboundSink, recipientBuffer.Items);
                }
            }

            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
            slotBuffer.Dispose();
            recipientBuffer.Dispose();
        }
    }

    /// <summary>
    /// Toggles Creative Mode flight and terrain/entity no-clip for <paramref name="connectionId"/> (ADR-078).
    /// </summary>
    public OpStatus TrySetCreativeFlight(ulong connectionId, bool isFlying)
    {
        PlayerStatsSnapshot statsSnap = default;
        PostLockBuffer<CooldownEntry> cooldownBuffer = new(stackalloc CooldownEntry[StackCooldownCap]);
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                    state.IsDead ||
                    !state.IsCreative)
                {
                    return OpStatus.Forbidden;
                }

                this.ApplyCreativeStateLocked(state, creative: true, flying: isFlying);
                if (!_clock.IsDrainingCommands)
                {
                    statsSnap = _statsSnapshots.Build(state, clearLevelUpPending: false);
                    this.SnapshotCooldownsLocked(state, ref cooldownBuffer);
                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                IPlayerStateSink playerSink = _outboundSink;
                playerSink.SendPlayerStatsSync(connectionId, in statsSnap, cooldownBuffer.Items);
            }

            return OpStatus.Ok;
        }
        finally
        {
            cooldownBuffer.Dispose();
        }
    }

    private void StageMutationSlotsLocked(ulong connectionId)
    {
        for (int i = 0; i < _mutationSlotScratch.Count; i++)
        {
            (ushort idx, ItemSlot slot) = _mutationSlotScratch[i];
            _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, idx, slot));
        }
    }

    private void SnapshotCooldownsLocked(PlayerState state, ref PostLockBuffer<CooldownEntry> buffer)
    {
        _immediateCooldownScratch.Clear();
        _statsSnapshots.CollectCooldowns(state, _immediateCooldownScratch);
        buffer.CopyFrom(_immediateCooldownScratch);
    }

    private void SnapshotNearbyRecipientsLocked(PlayerState state, ref PostLockBuffer<ulong> buffer)
    {
        if (!_simulation.Entities.HasTransform(state.Entity))
        {
            buffer.Dispose();
            return;
        }

        _viewers.CollectViewers(_simulation.Entities.GetTransform(state.Entity).Position, _recipientScratch);
        buffer.CopyFrom(_recipientScratch);
    }

    private static ItemSlot BuildCreativeItemSlot(ItemArchetype def, int requestedQuantity)
    {
        int qty = Math.Clamp(requestedQuantity, 1, Math.Max(1, def.MaxStackSize));
        float durability = def.MaxDurability > 0f ? def.MaxDurability : 0f;
        return new ItemSlot(def.Id, qty, Durability: durability, UpgradeLevel: 0, FreshnessSeconds: 0f);
    }
}

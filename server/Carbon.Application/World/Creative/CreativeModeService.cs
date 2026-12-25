// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Permissions;
using Carbon.Application.World.Codex;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Water;
using Carbon.Contracts.Common;
using Carbon.Contracts.Items;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Creative;
using Carbon.Maps.Hydrology;
using Carbon.Progression.Modes;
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
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _mutationSlotScratch = new(8);
    private bool _singleplayerMode;
    private GameMode _singleplayerDefaultGameMode = GameMode.Survival;
    private ISingleplayerCheatsOverride? _singleplayerCheatsOverride;
    private IConnectionRoleTracker? _roleTracker;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly WorldTables _tables;
    private readonly PlayerTradeTable _trades;
    private readonly OutboundTickBuffer _outbound;
    private readonly CodexSender _codex;
    private readonly CharacterProgressionService _progression;
    private readonly float _entityRadius;
    private readonly uint _playerLayer;
    private readonly ICharacterChanges _characters;
    private readonly ICreativeMarks _marks;
    private readonly IWornGear _gear;

    public CreativeModeService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        WorldTables tables,
        PlayerTradeTable trades,
        OutboundTickBuffer outbound,
        CodexSender codex,
        CharacterProgressionService progression,
        float entityRadius,
        uint playerLayer,
        ICharacterChanges characters,
        ICreativeMarks marks,
        IWornGear gear)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _tables = tables;
        _trades = trades;
        _outbound = outbound;
        _codex = codex;
        _progression = progression;
        _entityRadius = entityRadius;
        _playerLayer = playerLayer;
        _characters = characters;
        _marks = marks;
        _gear = gear;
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
            CreativeChange change = CreativeModeRule.OnChange(allowCheats, defaultMode, requestedMode);
            if (change.Kind == CreativeChangeKind.Forbidden)
            {
                return OpStatus.Forbidden;
            }

            if (change.Kind == CreativeChangeKind.Apply)
            {
                foreach (KeyValuePair<ulong, PlayerState> kvp in _players)
                {
                    PlayerState state = kvp.Value;
                    if (change.EndsGodMode)
                    {
                        state.IsGodMode = false;
                    }

                    CreativeStanding standing = change.StandingOf(state.IsCreativeFlying);
                    this.ApplyCreativeStateLocked(state, standing.Creative, standing.Flying);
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
        bool roleAllows = _singleplayerMode || _roleTracker is null ||
            _roleTracker.ResolveConnectionRole(connectionId).HasPermission(CommandPermissions.GameMode);
        CreativeStanding standing = CreativeModeRule.OnEntry(
            _singleplayerMode,
            _singleplayerCheatsOverride?.IsSingleplayerAllowCheatsEnabled ?? false,
            _singleplayerDefaultGameMode,
            roleAllows,
            state.SourceCharacter.Flags);
        this.ApplyCreativeStateLocked(state, standing.Creative, standing.Flying);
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

        Collider2D current = _simulation.Entities.HasCollider(state.Entity)
            ? _simulation.Entities.GetCollider(state.Entity)
            : new Collider2D(ColliderKind.Circle, _entityRadius, default, false, _playerLayer, uint.MaxValue);
        _simulation.Entities.SetCollider(state.Entity, CreativeBody.ColliderFor(current, effectiveFlying));

        JumpComponent jump = _simulation.Entities.TryGetComponent(state.Entity, out JumpComponent existingJump)
            ? existingJump
            : default;
        if (CreativeBody.TryAdjustJump(ref jump, effectiveFlying))
        {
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
        bool broadcastEquip = false;

        lock (_gate)
        {
            if (!_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !state.IsCreative ||
                _trades.IsBagFrozen(connectionId))
            {
                return OpStatus.Forbidden;
            }

            Span<ItemSlot> before = stackalloc ItemSlot[state.Inventory.Capacity];
            state.Inventory.Slots.CopyTo(before);
            Span<ItemSlot> buffer = stackalloc ItemSlot[state.Inventory.Capacity];
            InventoryDraft draft = InventoryDraft.Begin(before, buffer);
            switch (operation)
            {
                case CreativeInventoryOp.ClearBackpack:
                    CreativeBag.Clear(in draft);
                    break;

                case CreativeInventoryOp.SetSlot:
                    if (!CreativeBag.TrySetSlot(_tables.ItemRules, in draft, targetSlot, itemId, quantity))
                    {
                        return OpStatus.Invalid;
                    }

                    break;

                case CreativeInventoryOp.AddToBag:
                    if (!CreativeBag.TryAdd(_tables.ItemRules, in draft, itemId, quantity))
                    {
                        return OpStatus.Invalid;
                    }

                    break;

                default:
                    return OpStatus.Invalid;
            }

            draft.CommitTo(state.Inventory);
            _mutationSlotScratch.Clear();
            InventorySlotRules.CollectModifiedSlots(before, state.Inventory.Slots, _mutationSlotScratch);

            // A slot that was given a stack is told even when it held the same one.
            if (operation == CreativeInventoryOp.SetSlot && itemId != 0 && quantity != 0 && _mutationSlotScratch.Count == 0)
            {
                _mutationSlotScratch.Add((targetSlot, state.Inventory.GetSlot(targetSlot)));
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

            _outbound.StageSlotChanges(connectionId, _mutationSlotScratch);
            if (broadcastEquip)
            {
                _gear.BroadcastEquipment(state);
            }
        }

        return OpStatus.Ok;
    }

    /// <summary>
    /// Toggles Creative Mode flight and terrain/entity no-clip for <paramref name="connectionId"/> (ADR-078).
    /// </summary>
    public OpStatus TrySetCreativeFlight(ulong connectionId, bool isFlying)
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
        }

        return OpStatus.Ok;
    }
}

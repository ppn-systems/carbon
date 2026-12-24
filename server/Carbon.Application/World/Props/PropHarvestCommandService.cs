// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Simulation.World;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Stamina;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props.Growth;

namespace Carbon.Application.World.Props;

/// <summary>The harvest key: one swing of the held tool at the prop on a tile.</summary>
internal sealed class PropHarvestCommandService
{
    private const uint AttackAbilityId = PlayerActionService.AttackAbilityId;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly PropHarvestService _props;
    private readonly TileReach _reach;
    private readonly AbilityCooldowns _cooldowns;
    private readonly StaminaService _stamina;
    private readonly NeedsService _needs;
    private readonly AreaOfInterest _area;
    private readonly PlayerUpdateReplicator _updates;
    private readonly OutboundTickBuffer _outbound;
    private readonly IWorldOutboundSink _sink;
    private readonly Func<ItemRules> _itemRules;
    private readonly IWorldClock _clock;
    private readonly IPlayerVehicles _riders;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly bool _isForbidden;

    /// <summary>Initializes a new instance of the <see cref="PropHarvestCommandService"/> class.</summary>
    public PropHarvestCommandService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        PropHarvestService props,
        TileReach reach,
        AbilityCooldowns cooldowns,
        StaminaService stamina,
        NeedsService needs,
        AreaOfInterest area,
        PlayerUpdateReplicator updates,
        OutboundTickBuffer outbound,
        IWorldOutboundSink sink,
        Func<ItemRules> itemRules,
        IWorldClock clock,
        IPlayerVehicles riders,
        float tileSize,
        ushort tickRate,
        bool isForbidden)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _props = props;
        _reach = reach;
        _cooldowns = cooldowns;
        _stamina = stamina;
        _needs = needs;
        _area = area;
        _updates = updates;
        _outbound = outbound;
        _sink = sink;
        _itemRules = itemRules;
        _clock = clock;
        _riders = riders;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _isForbidden = isForbidden;
    }

    /// <summary>
    /// Harvests or damages the natural prop on the tile. Runs synchronously; packet handlers go through
    /// <see cref="AuthoritativeWorld.SubmitHarvestPropAsync"/> so it executes inside the tick (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY)
    {
        if (_isForbidden)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

        OpStatus outcomeStatus = OpStatus.Ok;
        PostLockBuffer<ulong> recipientBuffer = new(stackalloc ulong[PlayerUpdateReplicator.StackRecipientCap]);
        PostLockBuffer<(ushort SlotIndex, ItemSlot Slot)> slotBuffer = new(stackalloc (ushort, ItemSlot)[PlayerUpdateReplicator.StackSlotCap]);
        uint revision;
        float durability;
        bool isDestroyed = false;
        TreeGrowthStage stage;
        bool dispatchImmediate = false;

        try
        {
            lock (_gate)
            {
                // The "harvest nearby" key deliberately reaches the interact range (the client searches +/-2 tiles).
                // Audit SA-8: that reach is 4 tiles, so it must not reach through a wall. A tool swing on the tick path needs
                // no such check: its 52 px reach cannot span a solid tile and the player's body.
                if (!_reach.TryResolveAlivePlayer(connectionId, tileX, tileY, out PlayerState? state, out WorldMutationOutcome failure))
                {
                    return failure;
                }

                if (_riders.IsRiding(state))
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0); // ADR-105 D3
                }

                // Shares the attack cooldown with the tick-path tool swing, so the packet path cannot strike faster
                // than a normal swing (previously only the global per-connection packet limit applied).
                if (!state.IsCreative &&
                    (!_cooldowns.IsReady(state.Entity, AttackAbilityId) ||
                     !_cooldowns.IsReady(state.Entity, PlayerActionService.ActionLockAbilityId)))
                {
                    return new WorldMutationOutcome(OpStatus.RateLimited, 0);
                }

                if (!_chunkWorld.TryGetPropAt(tileX, tileY, out MapProp existing) ||
                    existing.Type == MapPropKind.None ||
                    existing.Destructibility.IsDestroyed)
                {
                    return new WorldMutationOutcome(OpStatus.NotFound, 0);
                }

                if (!existing.Destructibility.IsDestructible)
                {
                    return new WorldMutationOutcome(OpStatus.Forbidden, 0);
                }

                ItemSlot activeSlot = ToolUsagePolicy.GetWieldable(
                    _itemRules(),
                    state.Session.SelectedHotbarSlot < state.Inventory.Capacity
                        ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
                        : ItemSlot.Empty,
                    ushort.MaxValue);

                // ADR-033: the harvest key swings the held tool, so it pays the same stamina as a tick-path swing.
                if (!state.IsCreative && !_stamina.TrySpend(state, _stamina.GetSwingCost(state, _itemRules(), in activeSlot)))
                {
                    return new WorldMutationOutcome(OpStatus.RateLimited, 0);
                }

                _cooldowns.Start(state.Entity, AttackAbilityId, _needs.ScaleAttackCooldown(state.Entity, PlayerActionService.GetAttackCooldownTicks(_tickRate, state.Stats.AttackSpeedMultiplier)));

                _slotScratch.Clear();
                PropStrikeOutcome strike = _props.Strike(state, tileX, tileY, in existing, in activeSlot, replicateToolWear: false, out ItemSlot? toolWear);
                if (toolWear.HasValue)
                {
                    _slotScratch.Add((state.Session.SelectedHotbarSlot, toolWear.Value));
                }

                revision = strike.Revision;
                durability = strike.Prop.Destructibility.CurrentDurability;
                stage = strike.Prop.GrowthStage;
                isDestroyed = strike.Damaged && strike.Prop.Destructibility.IsDestroyed;
                outcomeStatus = strike.Damaged ? OpStatus.Ok : OpStatus.Forbidden;

                if (_clock.IsDrainingCommands)
                {
                    (int offset, int count) = _area.AppendTileRecipients(tileX, tileY);
                    if (count > 0)
                    {
                        _outbound.Pending.PropChanges.Add(new OutboundPropChange(
                            offset,
                            count,
                            tileX,
                            tileY,
                            durability,
                            isDestroyed,
                            stage));
                    }

                    _updates.StageSlots(connectionId, _slotScratch);
                    if (!strike.Damaged && count == 0 && _slotScratch.Count == 0)
                    {
                        return new WorldMutationOutcome(OpStatus.Forbidden, 0);
                    }
                }
                else
                {
                    _area.SnapshotTileViewers(tileX, tileY, ref recipientBuffer);
                    slotBuffer.CopyFrom(_slotScratch);
                    if (!strike.Damaged && recipientBuffer.Count == 0 && slotBuffer.Count == 0)
                    {
                        return new WorldMutationOutcome(OpStatus.Forbidden, 0);
                    }

                    dispatchImmediate = true;
                }
            }

            if (dispatchImmediate)
            {
                if (recipientBuffer.Count > 0)
                {
                    ReadOnlySpan<ulong> recipients = recipientBuffer.Items;
                    IWorldMutationSink mutationSink = _sink;
                    mutationSink.SendPropChanged(recipients, tileX, tileY, durability, isDestroyed, (byte)stage);
                }

                if (slotBuffer.Count > 0)
                {
                    ReadOnlySpan<(ushort SlotIndex, ItemSlot Slot)> slots = slotBuffer.Items;
                    _updates.SendSlots(connectionId, slots);
                }
            }

            return new WorldMutationOutcome(outcomeStatus, outcomeStatus == OpStatus.Ok ? revision : 0);
        }
        finally
        {
            recipientBuffer.Dispose();
            slotBuffer.Dispose();
        }
    }
}

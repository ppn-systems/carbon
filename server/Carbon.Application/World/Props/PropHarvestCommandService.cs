// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Application.World.Actions;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Construction;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Stamina;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using System;
using System.Threading.Tasks;
using Carbon.Application.World.Commands;

namespace Carbon.Application.World.Props;

/// <summary>The harvest key: one swing of the held tool at the prop on a tile.</summary>
internal sealed class PropHarvestCommandService : IWorldHarvestService, IWorldCommandHandler
{
    private readonly WorldCommandQueue _commands;
    private const uint AttackAbilityId = PlayerActionService.AttackAbilityId;
    private readonly List<(ushort SlotIndex, ItemSlot Slot)> _slotScratch = new(8);

    private readonly Lock _gate;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly PropStrikeService _strikes;
    private readonly PropChangeNotice _notice;
    private readonly TileReach _reach;
    private readonly AbilityCooldowns _cooldowns;
    private readonly StaminaService _stamina;
    private readonly NeedsService _needs;
    private readonly PlayerUpdateReplicator _updates;
    private readonly WorldTables _tables;
    private readonly PlayerVehicles _riders;
    private readonly ushort _tickRate;
    private readonly bool _isForbidden;

    /// <summary>Initializes a new instance of the <see cref="PropHarvestCommandService"/> class.</summary>
    public PropHarvestCommandService(
        Lock gate,
        ChunkWorld2D chunkWorld,
        PropStrikeService strikes,
        PropChangeNotice notice,
        TileReach reach,
        AbilityCooldowns cooldowns,
        StaminaService stamina,
        NeedsService needs,
        PlayerUpdateReplicator updates,
        WorldTables tables,
        PlayerVehicles riders,
        ushort tickRate,
        bool isForbidden,
        WorldCommandQueue commands)
    {
        _commands = commands;
        _gate = gate;
        _chunkWorld = chunkWorld;
        _strikes = strikes;
        _notice = notice;
        _reach = reach;
        _cooldowns = cooldowns;
        _stamina = stamina;
        _needs = needs;
        _updates = updates;
        _tables = tables;
        _riders = riders;
        _tickRate = tickRate;
        _isForbidden = isForbidden;
    }

    /// <summary>
    /// Harvests or damages the natural prop on the tile. Runs synchronously; packet handlers go through
    /// <see cref="SubmitHarvestPropAsync"/> so it executes inside the tick (ADR-017).
    /// </summary>
    public WorldMutationOutcome TryHarvestProp(ulong connectionId, int tileX, int tileY)
    {
        if (_isForbidden)
        {
            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }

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

            ItemSlot activeSlot = state.Session.SelectedHotbarSlot < state.Inventory.Capacity
                ? state.Inventory.GetSlot(state.Session.SelectedHotbarSlot)
                : ItemSlot.Empty;

            // ADR-033: the harvest key swings the held tool, so it pays the same stamina as a tick-path swing.
            if (!state.IsCreative && !_stamina.TrySpend(state, _stamina.GetSwingCost(state, _tables.ItemRules, in activeSlot)))
            {
                return new WorldMutationOutcome(OpStatus.RateLimited, 0);
            }

            _cooldowns.Start(state.Entity, AttackAbilityId, PlayerActionService.TakeAttackCooldownTicks(_tickRate, state, _needs));

            _slotScratch.Clear();
            PropStrikeOutcome strike = _strikes.Strike(state, tileX, tileY, in existing, in activeSlot, out ItemSlot? toolWear);
            if (toolWear.HasValue)
            {
                _slotScratch.Add((state.Session.SelectedHotbarSlot, toolWear.Value));
            }

            _notice.Tell(
                tileX,
                tileY,
                strike.Prop.Destructibility.CurrentDurability,
                strike.Damaged && strike.Prop.Destructibility.IsDestroyed,
                strike.Prop.GrowthStage);

            _updates.StageSlots(connectionId, _slotScratch);
            if (strike.Damaged)
            {
                return new WorldMutationOutcome(OpStatus.Ok, strike.Revision);
            }

            return new WorldMutationOutcome(OpStatus.Forbidden, 0);
        }
    }


    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.HarvestProp];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY) =>
        _commands.SubmitAsync(WorldCommandKind.HarvestProp, connectionId, tileX, tileY);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => this.TryHarvestProp(command.ConnectionId, command.TileX, command.TileY);
}

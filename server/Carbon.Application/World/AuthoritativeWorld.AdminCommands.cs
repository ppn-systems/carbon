// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Admin;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Application.World.StatusEffects;
using Carbon.Contracts.Common;
using Carbon.Creatures;
using Carbon.Creatures.Definitions;
using Carbon.Economy.Currency;
using Carbon.Items.Containers;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    private readonly ConcurrentQueue<PendingAdminAction> _pendingAdminActions = new();
    private WorldAdminNavigationHandler? _adminNavigation;
    private WorldAdminInventoryHandler? _adminInventory;
    private WorldAdminCombatHandler? _adminCombat;
    private WorldAdminEnvironmentHandler? _adminEnvironment;
    private string[]? _worldIds;

    /// <summary>Gets the world outbound sink so <see cref="WorldDirectory"/> can dispatch admin transfer packets outside locks.</summary>
    internal IWorldOutboundSink OutboundSink => _outboundSink;

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds ??= [this.WorldId];

    /// <inheritdoc/>
    public ulong GetWorldSeed(ulong connectionId = 0UL) => this.WorldSeed;

    // Internal bridges for Carbon.Application.World.Admin handlers (all called while _gate is held).
    internal const uint AdminMonsterLayer = MonsterLayer;
    internal const uint AdminPlayerLayer = PlayerLayer;
    internal WorldSimulation AdminSimulation => _simulation;
    internal ChunkWorld2D AdminChunkWorld => _chunkWorld;
    internal PlayerRegistry AdminPlayers => _players;
    internal Dictionary<ulong, NpcActorMeta> AdminActorsByNetworkId => _actorsByNetworkId;
    internal MonsterCatalog AdminCreatureCatalog => _creatureCatalog;
    internal CreatureSystems AdminCreatures => _creatures;
    internal StatusEffectService AdminStatusEffects => _statusEffects;
    internal OutboundTickBuffer AdminOutbound => _outbound;
    internal WorldEnvironmentState AdminEnvironment => _environment;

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

    internal PlayerState? AdminResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId)
    {
        ulong id = targetConnId != 0UL ? targetConnId : actorConnId;
        if (id != 0UL && _players.TryGetByConnection(id, out PlayerState? state) && _simulation.Entities.HasTransform(state.Entity))
        {
            return state;
        }

        return null;
    }

    internal void AdminTeleportPlayerLocked(PlayerState target, Vector2 destWorldPos)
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

    internal void AdminSpawnGroundLootLocked(Vector2 pos, in ItemSlot slot) => this.SpawnGroundLootLocked(pos, in slot);

    internal void AdminMarkCharacterDirtyLocked(PlayerState state, bool inventoryChanged) => this.MarkCharacterDirtyLocked(state, inventoryChanged);

    internal void AdminRecomputeDerivedStatsLocked(PlayerState state) => this.RecomputeDerivedStatsLocked(state);

    internal void AdminEnqueueStatsSyncLocked(PlayerState state, bool leveledUp) => this.EnqueueStatsSyncLocked(state, leveledUp);

    internal void AdminEnqueueEquipmentBroadcastLocked(PlayerState state, Vector2 pos) => this.EnqueueEquipmentBroadcastLocked(state, pos);

    internal void AdminQueueCombatHitLocked(Vector2 pos, ulong attackerNetId, ulong victimNetId, float damage, float remainingHp, bool isCrit, bool isKill) =>
        this.QueueCombatHitLocked(pos, attackerNetId, victimNetId, damage, remainingHp, isCrit, isKill);

    internal void AdminKillPlayerLocked(PlayerState victim, ulong killerNetId, Vector2 pos, DeathCause cause) =>
        this.KillPlayerLocked(victim, killerNetId, pos, cause);

    internal void AdminRespawnLocked(PlayerState target, bool teleportToSanctuary) => this.RespawnLocked(target, teleportToSanctuary);

    internal void AdminGrantExperienceLocked(PlayerState target, uint amount) => this.GrantExperienceLocked(target, amount, out _);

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
        _adminNavigation ??= new WorldAdminNavigationHandler(this);
        _adminInventory ??= new WorldAdminInventoryHandler(this);
        _adminCombat ??= new WorldAdminCombatHandler(this);
        _adminEnvironment ??= new WorldAdminEnvironmentHandler(this);

        return req.Kind switch
        {
            AdminWorldActionKind.QueryPosition => _adminNavigation.QueryPositionLocked(req),
            AdminWorldActionKind.TeleportToCoords => _adminNavigation.TeleportCoordsLocked(req),
            AdminWorldActionKind.TeleportToPlayer => _adminNavigation.TeleportPlayerLocked(req),
            AdminWorldActionKind.TeleportToSpawn => _adminNavigation.TeleportSpawnLocked(req),
            AdminWorldActionKind.ResolvePlayerSelector => _adminNavigation.ResolvePlayerSelectorLocked(req),
            AdminWorldActionKind.GiveItem => _adminInventory.GiveItemLocked(req),
            AdminWorldActionKind.ClearInventory => _adminInventory.ClearInventoryLocked(req),
            AdminWorldActionKind.ModifyGold => _adminInventory.ModifyCurrencyLocked(req, CurrencyKind.Gold),
            AdminWorldActionKind.ModifyDiamond => _adminInventory.ModifyCurrencyLocked(req, CurrencyKind.Diamond),
            AdminWorldActionKind.RepairAll => _adminInventory.RepairAllLocked(req),
            AdminWorldActionKind.EnchantHeldItem => _adminInventory.EnchantHeldLocked(req),
            AdminWorldActionKind.AddExperience => _adminInventory.AddXpLocked(req),
            AdminWorldActionKind.SetLevel => _adminInventory.SetLevelLocked(req),
            AdminWorldActionKind.SummonCreature => _adminCombat.SummonCreatureLocked(req),
            AdminWorldActionKind.KillTarget => _adminCombat.KillTargetLocked(req),
            AdminWorldActionKind.HealPlayer => _adminCombat.HealPlayerLocked(req),
            AdminWorldActionKind.FeedPlayer => _adminCombat.FeedPlayerLocked(req),
            AdminWorldActionKind.ApplyStatusEffect => _adminCombat.ApplyStatusEffectLocked(req),
            AdminWorldActionKind.ClearStatusEffects => _adminCombat.ClearStatusEffectsLocked(req),
            AdminWorldActionKind.ToggleGodMode => _adminCombat.ToggleGodModeLocked(req),
            AdminWorldActionKind.SetTime => _adminEnvironment.SetTimeLocked(req),
            AdminWorldActionKind.AddTime => _adminEnvironment.AddTimeLocked(req),
            AdminWorldActionKind.FreezeTime => _adminEnvironment.FreezeTimeLocked(req),
            AdminWorldActionKind.QueryTime => _adminEnvironment.QueryTimeLocked(),
            AdminWorldActionKind.SetWeather => _adminEnvironment.SetWeatherLocked(req),
            AdminWorldActionKind.LocatePoi => this.ExecuteLocatePoiCore(req),
            _ => AdminWorldOutcome.Failed(OpStatus.Invalid),
        };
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
            (fromX, fromY) = this.ResolveLocateOriginLocked(req.ActorConnectionId);
        }

        return WorldPoiLocator.LocateTarget(procGen, req.StringArg0, fromX, fromY);
    }

    private AdminWorldOutcome ExecuteLocatePoiCore(AdminWorldRequest req)
    {
        if (_generator is not ProceduralWorldGenerator procGen)
        {
            return AdminWorldOutcome.Failed(OpStatus.Forbidden);
        }

        (int fromX, int fromY) = this.ResolveLocateOriginLocked(req.ActorConnectionId);
        return WorldPoiLocator.LocateTarget(procGen, req.StringArg0, fromX, fromY);
    }

    private (int X, int Y) ResolveLocateOriginLocked(ulong actorConnId)
    {
        PlayerState? anchor = this.AdminResolveTargetPlayerLocked(actorConnId, 0UL);
        return anchor is not null && _simulation.Entities.HasTransform(anchor.Entity)
            ? ((int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.X / this.TileSize),
               (int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.Y / this.TileSize))
            : _chunkWorld.SpawnTile;
    }

    private sealed class PendingAdminAction(AdminWorldRequest request)
    {
        public AdminWorldRequest Request { get; } = request;
        public TaskCompletionSource<AdminWorldOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

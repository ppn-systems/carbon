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
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Progression;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    private readonly ConcurrentQueue<PendingAdminAction> _pendingAdminActions = new();
    private AdminHost? _adminHost;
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

    /// <inheritdoc/>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null)
    {
        lock (_gate)
        {
            return _environment.Snapshot(_currentTick);
        }
    }

    /// <inheritdoc/>
    public bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel)
    {
        worldId = this.WorldId;
        if (connectionId == 0UL)
        {
            playerLevel = 1;
            return false;
        }

        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? player))
            {
                playerLevel = player.Level;
                return true;
            }
        }

        playerLevel = 1;
        return false;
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

    private PlayerState? ResolveAdminTargetPlayerLocked(ulong targetConnId, ulong actorConnId)
    {
        ulong id = targetConnId != 0UL ? targetConnId : actorConnId;
        if (id != 0UL && _players.TryGetByConnection(id, out PlayerState? state) && _simulation.Entities.HasTransform(state.Entity))
        {
            return state;
        }

        return null;
    }

    private void TeleportAdminPlayerLocked(PlayerState target, Vector2 destWorldPos)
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
        _adminHost ??= new AdminHost(this);
        _adminNavigation ??= new WorldAdminNavigationHandler(_adminHost);
        _adminInventory ??= new WorldAdminInventoryHandler(_adminHost);
        _adminCombat ??= new WorldAdminCombatHandler(_adminHost);
        _adminEnvironment ??= new WorldAdminEnvironmentHandler(_adminHost);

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
            AdminWorldActionKind.QueryMoon => _adminEnvironment.QueryMoonLocked(),
            AdminWorldActionKind.SetMoon => _adminEnvironment.SetMoonLocked(req),
            AdminWorldActionKind.SetNightEvent => _adminEnvironment.SetNightEventLocked(req),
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
        PlayerState? anchor = this.ResolveAdminTargetPlayerLocked(actorConnId, 0UL);
        return anchor is not null && _simulation.Entities.HasTransform(anchor.Entity)
            ? ((int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.X / this.TileSize),
               (int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.Y / this.TileSize))
            : _chunkWorld.SpawnTile;
    }

    private sealed class AdminHost(AuthoritativeWorld world) : IWorldAdminHost
    {
        public string WorldId => world.WorldId;
        public float TileSize => world.TileSize;
        public ulong CurrentTick => world.CurrentTick;
        public ushort TickRate => world.TickRate;
        public uint MonsterLayer => AuthoritativeWorld.MonsterLayer;
        public uint PlayerLayer => AuthoritativeWorld.PlayerLayer;
        public WorldSimulation Simulation => world._simulation;
        public ChunkWorld2D ChunkWorld => world._chunkWorld;
        public PlayerRegistry Players => world._players;
        public Dictionary<ulong, NpcActorMeta> ActorsByNetworkId => world._actorsByNetworkId;
        public MonsterCatalog CreatureCatalog => world._creatureCatalog;
        public CreatureSystems Creatures => world._creatures;
        public StatusEffectService StatusEffects => world._statusEffects;
        public OutboundTickBuffer Outbound => world._outbound;
        public WorldEnvironmentState Environment => world._environment;
        public ItemRules ItemRules => world.ItemRules;
        public ProgressionConfig Progression => world.Progression;

        public PlayerState? ResolveTargetPlayerLocked(ulong targetConnId, ulong actorConnId) =>
            world.ResolveAdminTargetPlayerLocked(targetConnId, actorConnId);

        public void TeleportPlayerLocked(PlayerState target, Vector2 destWorldPos) =>
            world.TeleportAdminPlayerLocked(target, destWorldPos);

        public void SpawnGroundLootLocked(Vector2 pos, in ItemSlot slot) =>
            world.SpawnGroundLootLocked(pos, in slot);

        public void MarkCharacterDirtyLocked(PlayerState state, bool inventoryChanged) =>
            world.MarkCharacterDirtyLocked(state, inventoryChanged);

        public void RecomputeDerivedStatsLocked(PlayerState state) =>
            world.RecomputeDerivedStatsLocked(state);

        public void EnqueueStatsSyncLocked(PlayerState state, bool leveledUp) =>
            world.EnqueueStatsSyncLocked(state, leveledUp);

        public void EnqueueEquipmentBroadcastLocked(PlayerState state, Vector2 pos) =>
            world.EnqueueEquipmentBroadcastLocked(state, pos);

        public void QueueCombatHitLocked(Vector2 pos, ulong attackerNetId, ulong victimNetId, float damage, float remainingHp, bool isCrit, bool isKill) =>
            world.QueueCombatHitLocked(pos, attackerNetId, victimNetId, damage, remainingHp, isCrit, isKill);

        public void KillPlayerLocked(PlayerState victim, ulong killerNetId, Vector2 pos, DeathCause cause) =>
            world.KillPlayerLocked(victim, killerNetId, pos, cause);

        public void RespawnLocked(PlayerState target, bool teleportToSanctuary) =>
            world.RespawnLocked(target, teleportToSanctuary);

        public void GrantExperienceLocked(PlayerState target, uint amount) =>
            world.GrantExperienceLocked(target, amount, out _);

        public void StageLevelChangeLocked(PlayerState state) =>
            world.StageLevelChangeLocked(state);
    }

    private sealed class PendingAdminAction(AdminWorldRequest request)
    {
        public AdminWorldRequest Request { get; } = request;
        public TaskCompletionSource<AdminWorldOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

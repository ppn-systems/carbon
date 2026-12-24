// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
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
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Admin;
using Carbon.Progression.Config;

namespace Carbon.Application.World;

public sealed partial class AuthoritativeWorld
{
    private readonly ConcurrentQueue<PendingAdminAction> _pendingAdminActions = new();
    private AdminHost? _adminHost;
    private WorldAdminNavigationService? _adminNavigation;
    private WorldAdminInventoryService? _adminInventory;
    private WorldAdminCombatService? _adminCombat;
    private WorldAdminEnvironmentService? _adminEnvironment;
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
                playerLevel = (ushort)_progressionService.Config.GetEquivalentStage(player.Power);
                return true;
            }
        }

        playerLevel = 1;
        return false;
    }

    /// <inheritdoc/>
    public ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ct.IsCancellationRequested)
        {
            return ValueTask.FromCanceled<WorldAdminOutcome>(ct);
        }

        if (!string.IsNullOrWhiteSpace(worldId) && !string.Equals(worldId.Trim(), this.WorldId, StringComparison.OrdinalIgnoreCase))
        {
            return ValueTask.FromResult(WorldAdminOutcome.Failed(OpStatus.NotFound, worldId));
        }

        if (request.Kind == WorldAdminActionKind.LocatePoi)
        {
            return ValueTask.FromResult(this.ExecuteLocatePoiOffLock(request));
        }

        PendingAdminAction pending = new(request);
        _pendingAdminActions.Enqueue(pending);
        return ct.CanBeCanceled
            ? new ValueTask<WorldAdminOutcome>(pending.Completion.Task.WaitAsync(ct))
            : new ValueTask<WorldAdminOutcome>(pending.Completion.Task);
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
        if (_simulation.Entities.HasTransform(target.Entity))
        {
            _simulation.Entities.GetTransform(target.Entity).Position = destWorldPos;
        }

        _simulation.EnqueueCommand(SimulationCommand.Teleport(target.Entity, destWorldPos));
        if (_simulation.Entities.HasVelocity(target.Entity))
        {
            _simulation.Entities.SetVelocity(target.Entity, new Velocity2D(0f, 0f, 5f));
        }

        target.LastStreamedChunkX = Chunk2D.ToChunkCoord((int)MathF.Floor(destWorldPos.X / this.TileSize));
        target.LastStreamedChunkY = Chunk2D.ToChunkCoord((int)MathF.Floor(destWorldPos.Y / this.TileSize));
        _chunkWorld.UpdateAroundPosition(destWorldPos, chunkRadius: StreamChunkRadius, evictionRadius: 8, stream: target.Session.ConnectionId);
        this.PopulateWorldContentAroundLocked(destWorldPos);
        this.MarkCharacterDirtyLocked(target, inventoryChanged: false);
    }

    private void FailPendingAdminActions()
    {
        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            _ = pending.Completion.TrySetResult(WorldAdminOutcome.Failed(OpStatus.Conflict));
        }
    }

    private void DrainAdminActionsLocked()
    {
        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            WorldAdminOutcome outcome = this.ExecuteAdminActionLocked(pending.Request);
            _ = pending.Completion.TrySetResult(outcome);
        }
    }

    private WorldAdminOutcome ExecuteAdminActionLocked(WorldAdminRequest req)
    {
        _adminHost ??= new AdminHost(this);
        _adminNavigation ??= new WorldAdminNavigationService(_adminHost);
        _adminInventory ??= new WorldAdminInventoryService(_adminHost);
        _adminCombat ??= new WorldAdminCombatService(_adminHost);
        _adminEnvironment ??= new WorldAdminEnvironmentService(_adminHost);

        return req.Kind switch
        {
            WorldAdminActionKind.QueryPosition => _adminNavigation.QueryPositionLocked(req),
            WorldAdminActionKind.TeleportToCoords => _adminNavigation.TeleportCoordsLocked(req),
            WorldAdminActionKind.TeleportToPlayer => _adminNavigation.TeleportPlayerLocked(req),
            WorldAdminActionKind.TeleportToSpawn => _adminNavigation.TeleportSpawnLocked(req),
            WorldAdminActionKind.ResolvePlayerSelector => _adminNavigation.ResolvePlayerSelectorLocked(req),
            WorldAdminActionKind.GiveItem => _adminInventory.GiveItemLocked(req),
            WorldAdminActionKind.ClearInventory => _adminInventory.ClearInventoryLocked(req),
            WorldAdminActionKind.ModifyGold => _adminInventory.ModifyCurrencyLocked(req, CurrencyKind.Gold),
            WorldAdminActionKind.ModifyDiamond => _adminInventory.ModifyCurrencyLocked(req, CurrencyKind.Diamond),
            WorldAdminActionKind.RepairAll => _adminInventory.RepairAllLocked(req),
            WorldAdminActionKind.EnchantHeldItem => _adminInventory.EnchantHeldLocked(req),
            WorldAdminActionKind.AddExperience => _adminInventory.AddXpLocked(req),
            WorldAdminActionKind.SetLevel => _adminInventory.SetLevelLocked(req),
            WorldAdminActionKind.SummonCreature => _adminCombat.SummonCreatureLocked(req),
            WorldAdminActionKind.KillTarget => _adminCombat.KillTargetLocked(req),
            WorldAdminActionKind.HealPlayer => _adminCombat.HealPlayerLocked(req),
            WorldAdminActionKind.FeedPlayer => _adminCombat.FeedPlayerLocked(req),
            WorldAdminActionKind.ApplyStatusEffect => _adminCombat.ApplyStatusEffectLocked(req),
            WorldAdminActionKind.ClearStatusEffects => _adminCombat.ClearStatusEffectsLocked(req),
            WorldAdminActionKind.ToggleGodMode => _adminCombat.ToggleGodModeLocked(req),
            WorldAdminActionKind.SetGameMode => _adminCombat.SetGameModeLocked(req),
            WorldAdminActionKind.SetTime => _adminEnvironment.SetTimeLocked(req),
            WorldAdminActionKind.AddTime => _adminEnvironment.AddTimeLocked(req),
            WorldAdminActionKind.FreezeTime => _adminEnvironment.FreezeTimeLocked(req),
            WorldAdminActionKind.QueryTime => _adminEnvironment.QueryTimeLocked(),
            WorldAdminActionKind.SetWeather => _adminEnvironment.SetWeatherLocked(req),
            WorldAdminActionKind.QueryMoon => _adminEnvironment.QueryMoonLocked(),
            WorldAdminActionKind.SetMoon => _adminEnvironment.SetMoonLocked(req),
            WorldAdminActionKind.SetNightEvent => _adminEnvironment.SetNightEventLocked(req),
            WorldAdminActionKind.LocatePoi => this.ExecuteLocatePoiCore(req),
            _ => WorldAdminOutcome.Failed(OpStatus.Invalid),
        };
    }

    private WorldAdminOutcome ExecuteLocatePoiOffLock(WorldAdminRequest req)
    {
        int fromX;
        int fromY;
        lock (_gate)
        {
            (fromX, fromY) = this.ResolveLocateOriginLocked(req.ActorConnectionId);
        }

        return WorldLandmarkLocator.LocateTarget(_generator, req.StringArg0, fromX, fromY);
    }

    private WorldAdminOutcome ExecuteLocatePoiCore(WorldAdminRequest req)
    {
        (int fromX, int fromY) = this.ResolveLocateOriginLocked(req.ActorConnectionId);
        return WorldLandmarkLocator.LocateTarget(_generator, req.StringArg0, fromX, fromY);
    }

    private (int X, int Y) ResolveLocateOriginLocked(ulong actorConnId)
    {
        PlayerState? anchor = this.ResolveAdminTargetPlayerLocked(actorConnId, 0UL);
        return anchor is not null && _simulation.Entities.HasTransform(anchor.Entity)
            ? ((int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.X / this.TileSize),
               (int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.Y / this.TileSize))
            : _chunkWorld.SpawnTile;
    }

    private sealed class AdminHost(AuthoritativeWorld world) : IWorldAdminContext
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
        public Dictionary<ulong, NpcActorProfile> ActorsByNetworkId => world._actorsByNetworkId;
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

        public void CancelDuelLocked(PlayerState state)
        {
            world._duels.CancelLocked(state);

            // ADR-097: an admin act on a fighter sends them home first.
            if (state.Bout is War.WarFighter fighter)
            {
                world._war!.LeaveLocked(fighter);
            }
        }

        public void KillPlayerLocked(PlayerState victim, ulong killerNetId, Vector2 pos, DeathCause cause) =>
            world.KillPlayerLocked(victim, killerNetId, pos, cause);

        public void RespawnLocked(PlayerState target, bool teleportToSanctuary) =>
            world.RespawnLocked(target, teleportToSanctuary);

        public void SetPlayerCreativeModeLocked(PlayerState target, bool creative) =>
            world.SetPlayerCreativeModeLocked(target, creative);

        public void GrantPowerAndPotentialLocked(PlayerState target, ulong amount) =>
            world.GrantPowerAndPotentialLocked(target, amount);

        public void StageLevelChangeLocked(PlayerState state) =>
            world._power.StageLevelChange(state);
    }

    private sealed class PendingAdminAction(WorldAdminRequest request)
    {
        public WorldAdminRequest Request { get; } = request;
        public TaskCompletionSource<WorldAdminOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

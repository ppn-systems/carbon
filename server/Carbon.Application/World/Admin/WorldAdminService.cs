// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Contracts.Common;
using Carbon.Economy.Currency;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Admin;

/// <summary>Admin commands (ADR-065): they queue off the lock and run on the tick.</summary>
internal sealed class WorldAdminService
{
    private readonly ConcurrentQueue<PendingAdminAction> _pendingAdminActions = new();

    private readonly Lock _gate;
    private readonly string _worldId;
    private readonly float _tileSize;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly IWorldGenerator _generator;
    private readonly WorldEnvironmentState _environment;
    private readonly CharacterProgressionService _progression;
    private readonly IWorldClock _clock;
    private readonly AdminTargets _targets;
    private readonly WorldAdminNavigationService _navigation;
    private readonly AdminGear _gear;
    private readonly AdminGrants _grants;
    private readonly AdminBag _bag;
    private readonly AdminSummons _summons;
    private readonly AdminKills _kills;
    private readonly AdminVitals _vitals;
    private readonly AdminStatusEffects _effects;
    private readonly AdminPrivileges _privileges;
    private readonly WorldAdminEnvironmentService _environmentAdmin;

    public WorldAdminService(
        Lock gate,
        string worldId,
        float tileSize,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        IWorldGenerator generator,
        WorldEnvironmentState environment,
        CharacterProgressionService progression,
        IWorldClock clock,
        AdminTargets targets,
        WorldAdminNavigationService navigation,
        AdminGear gear,
        AdminGrants grants,
        AdminBag bag,
        AdminSummons summons,
        AdminKills kills,
        AdminVitals vitals,
        AdminStatusEffects effects,
        AdminPrivileges privileges,
        WorldAdminEnvironmentService environmentAdmin)
    {
        _gate = gate;
        _worldId = worldId;
        _tileSize = tileSize;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _generator = generator;
        _environment = environment;
        _progression = progression;
        _clock = clock;
        _targets = targets;
        _navigation = navigation;
        _gear = gear;
        _grants = grants;
        _bag = bag;
        _summons = summons;
        _kills = kills;
        _vitals = vitals;
        _effects = effects;
        _privileges = privileges;
        _environmentAdmin = environmentAdmin;
    }

    /// <summary>The world's environment as of the current tick.</summary>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot()
    {
        lock (_gate)
        {
            return _environment.Snapshot(_clock.CurrentTick);
        }
    }

    /// <summary>The world and level of a connected player.</summary>
    public bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel)
    {
        worldId = _worldId;
        if (connectionId == 0UL)
        {
            playerLevel = 1;
            return false;
        }

        lock (_gate)
        {
            if (_players.TryGetByConnection(connectionId, out PlayerState? player))
            {
                playerLevel = (ushort)_progression.Config.StagePower.GetEquivalentStage(player.Power);
                return true;
            }
        }

        playerLevel = 1;
        return false;
    }

    /// <summary>Queues an admin command for the next tick; locating a point of interest runs off the lock.</summary>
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

        if (!string.IsNullOrWhiteSpace(worldId) && !string.Equals(worldId.Trim(), _worldId, StringComparison.OrdinalIgnoreCase))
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

    public void FailPending()
    {
        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            _ = pending.Completion.TrySetResult(WorldAdminOutcome.Failed(OpStatus.Conflict));
        }
    }

    public void DrainLocked()
    {
        if (_pendingAdminActions.IsEmpty)
        {
            return;
        }

        while (_pendingAdminActions.TryDequeue(out PendingAdminAction? pending))
        {
            WorldAdminOutcome outcome = this.ExecuteAdminActionLocked(pending.Request);
            _ = pending.Completion.TrySetResult(outcome);
        }
    }

    private WorldAdminOutcome ExecuteAdminActionLocked(WorldAdminRequest req)
    {
        return req.Kind switch
        {
            WorldAdminActionKind.QueryPosition => _navigation.QueryPositionLocked(req),
            WorldAdminActionKind.TeleportToCoords => _navigation.TeleportCoordsLocked(req),
            WorldAdminActionKind.TeleportToPlayer => _navigation.TeleportPlayerLocked(req),
            WorldAdminActionKind.TeleportToSpawn => _navigation.TeleportSpawnLocked(req),
            WorldAdminActionKind.ResolvePlayerSelector => _navigation.ResolvePlayerSelectorLocked(req),
            WorldAdminActionKind.GiveItem => _bag.GiveItemLocked(req),
            WorldAdminActionKind.ClearInventory => _bag.ClearInventoryLocked(req),
            WorldAdminActionKind.ModifyGold => _grants.ModifyCurrencyLocked(req, CurrencyKind.Gold),
            WorldAdminActionKind.ModifyDiamond => _grants.ModifyCurrencyLocked(req, CurrencyKind.Diamond),
            WorldAdminActionKind.RepairAll => _gear.RepairAllLocked(req),
            WorldAdminActionKind.EnchantHeldItem => _gear.EnchantHeldLocked(req),
            WorldAdminActionKind.AddExperience => _grants.AddXpLocked(req),
            WorldAdminActionKind.SetLevel => _grants.SetLevelLocked(req),
            WorldAdminActionKind.SummonCreature => _summons.SummonCreatureLocked(req),
            WorldAdminActionKind.KillTarget => _kills.KillTargetLocked(req),
            WorldAdminActionKind.HealPlayer => _vitals.HealPlayerLocked(req),
            WorldAdminActionKind.FeedPlayer => _vitals.FeedPlayerLocked(req),
            WorldAdminActionKind.ApplyStatusEffect => _effects.ApplyStatusEffectLocked(req),
            WorldAdminActionKind.ClearStatusEffects => _effects.ClearStatusEffectsLocked(req),
            WorldAdminActionKind.ToggleGodMode => _privileges.ToggleGodModeLocked(req),
            WorldAdminActionKind.SetGameMode => _privileges.SetGameModeLocked(req),
            WorldAdminActionKind.RevokePrivileges => _privileges.RevokePrivilegesLocked(req),
            WorldAdminActionKind.SetTime => _environmentAdmin.SetTimeLocked(req),
            WorldAdminActionKind.AddTime => _environmentAdmin.AddTimeLocked(req),
            WorldAdminActionKind.FreezeTime => _environmentAdmin.FreezeTimeLocked(req),
            WorldAdminActionKind.QueryTime => _environmentAdmin.QueryTimeLocked(),
            WorldAdminActionKind.SetWeather => _environmentAdmin.SetWeatherLocked(req),
            WorldAdminActionKind.QueryMoon => _environmentAdmin.QueryMoonLocked(),
            WorldAdminActionKind.SetMoon => _environmentAdmin.SetMoonLocked(req),
            WorldAdminActionKind.SetNightEvent => _environmentAdmin.SetNightEventLocked(req),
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
        PlayerState? anchor = _targets.ResolveTargetPlayerLocked(actorConnId, 0UL);
        return anchor is not null && _simulation.Entities.HasTransform(anchor.Entity)
            ? ((int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.X / _tileSize),
               (int)MathF.Floor(_simulation.Entities.GetTransform(anchor.Entity).Position.Y / _tileSize))
            : _chunkWorld.SpawnTile;
    }

    private sealed class PendingAdminAction(WorldAdminRequest request)
    {
        public WorldAdminRequest Request { get; } = request;
        public TaskCompletionSource<WorldAdminOutcome> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

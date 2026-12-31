// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Sidecar;

namespace Carbon.Application.World;

/// <summary>What an operator asks of the server, handed to the world it is about (ADR-065).</summary>
public sealed class WorldOperatorDesk : IWorldAdminService, IWorldZoneTransferService
{
    private readonly IReadOnlyList<AuthoritativeWorld> _all;
    private readonly AuthoritativeWorld _default;
    private readonly WorldSessions _sessions;
    private readonly WorldTransfers _transfers;
    private readonly string[] _worldIds;

    internal WorldOperatorDesk(IReadOnlyList<AuthoritativeWorld> all, AuthoritativeWorld fallback, WorldSessions sessions, WorldTransfers transfers)
    {
        _all = all;
        _default = fallback;
        _sessions = sessions;
        _transfers = transfers;
        _worldIds = new string[all.Count];
        for (int i = 0; i < all.Count; i++)
        {
            _worldIds[i] = all[i].WorldId;
        }
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds;

    /// <inheritdoc/>
    public ulong GetWorldSeed(ulong connectionId = 0UL)
    {
        if (connectionId != 0UL && _sessions.TryGetWorldOf(connectionId, out AuthoritativeWorld? active))
        {
            return active.WorldSeed;
        }

        return _sessions.TryGetWorld("overworld", out AuthoritativeWorld? overworld) ? overworld.WorldSeed : _default.WorldSeed;
    }

    /// <inheritdoc/>
    public ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AuthoritativeWorld? target;
        if (!string.IsNullOrWhiteSpace(worldId))
        {
            if (!_sessions.TryGetWorld(worldId.Trim(), out target))
            {
                return ValueTask.FromResult(WorldAdminOutcome.Failed(OpStatus.NotFound, worldId));
            }
        }
        else if (request.TargetConnectionId != 0UL)
        {
            target = _sessions.WorldOf(request.TargetConnectionId);
        }
        else if (request.ActorConnectionId != 0UL)
        {
            target = _sessions.WorldOf(request.ActorConnectionId);
        }
        else
        {
            target = _default;
        }

        return target.Features.Admin.SubmitAdminActionAsync(request, worldId: null, ct);
    }

    /// <inheritdoc/>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null) =>
        (!string.IsNullOrWhiteSpace(worldId) && _sessions.TryGetWorld(worldId.Trim(), out AuthoritativeWorld? named) ? named : _default)
            .Features.AdminReads.GetEnvironmentSnapshot();

    /// <inheritdoc/>
    public bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel)
    {
        if (connectionId != 0UL && _sessions.WorldOf(connectionId).Features.AdminReads.TryGetPlayerContext(connectionId, out worldId, out playerLevel))
        {
            return true;
        }

        worldId = _default.WorldId;
        playerLevel = 1;
        return false;
    }

    /// <inheritdoc/>
    public void ExpelAccount(Guid accountId) => _sessions.Expel(accountId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, SeasonKind? season) =>
        _sessions.WorldOf(connectionId).Features.SeasonRequests.SubmitSeasonSwitchAsync(connectionId, season);

    /// <inheritdoc/>
    public OpStatus EnforceSingleplayerGameModePolicy(bool allowCheats, GameMode defaultMode, GameMode? requestedMode = null)
    {
        OpStatus overall = OpStatus.Ok;
        for (int i = 0; i < _all.Count; i++)
        {
            OpStatus result = _all[i].Features.CreativeModes.EnforceSingleplayerPolicy(allowCheats, defaultMode, requestedMode);
            if (result != OpStatus.Ok)
            {
                overall = result;
            }
        }

        return overall;
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitAdminWorldTransferAsync(
        ulong connectionId,
        string targetWorldId,
        Vector2? destinationWorldPosition = null,
        CancellationToken ct = default) =>
        ct.IsCancellationRequested
            ? ValueTask.FromCanceled<WorldTransferOutcome>(ct)
            : _transfers.TravelAsync(
                new WorldJourney(connectionId, targetWorldId, WorldTransferPurpose.Operator) { Destination = destinationWorldPosition },
                ct);
}

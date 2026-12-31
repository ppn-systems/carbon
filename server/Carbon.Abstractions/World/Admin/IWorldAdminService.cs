// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Contracts.Common.Seasons;

namespace Carbon.Abstractions.World.Admin;

/// <summary>
/// Tick-safe administrative world service executed on the owning world's fixed tick queue (ADR-065).
/// </summary>
public interface IWorldAdminService
{
    /// <summary>Gets the canonical identifiers of all loaded worlds hosted by this server.</summary>
    IReadOnlyList<string> WorldIds { get; }

    /// <summary>Gets the world generation seed for <paramref name="connectionId"/> (or primary playable world for console).</summary>
    ulong GetWorldSeed(ulong connectionId = 0UL);

    /// <summary>Submits an administrative action onto the owning world's fixed-tick queue.</summary>
    ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default);

    /// <summary>Gets the latest authoritative time/weather snapshot for <paramref name="worldId"/> (or default world).</summary>
    WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null);

    /// <summary>
    /// Looks up the active world zone ID and live character level for <paramref name="connectionId"/> when online.
    /// </summary>
    bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel);

    /// <summary>
    /// The account was kicked or banned: its characters do not stay in the world when their connections close, and
    /// those already lingering leave now (ADR-124 D8).
    /// </summary>
    void ExpelAccount(Guid accountId);

    /// <summary>Queues an administrator's event switch (ADR-109 D6); <see langword="null"/> follows the calendar again.</summary>
    ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, SeasonKind? season);

    /// <summary>Holds every player of a local world to the game mode its host allows.</summary>
    Carbon.Contracts.Common.OpStatus EnforceSingleplayerGameModePolicy(
        bool allowCheats,
        Carbon.Contracts.Common.Sidecar.GameMode defaultMode,
        Carbon.Contracts.Common.Sidecar.GameMode? requestedMode = null);
}

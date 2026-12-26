// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using System.Threading.Tasks;

namespace Carbon.Application.World;

/// <summary>Survival requests of whoever plays in any world: a player who wakes at a sanctuary out of a dungeon is taken home to it.</summary>
internal sealed class DungeonRecall(WorldSessions sessions, IWorldJourneys journeys, AuthoritativeWorld home) : IWorldSurvivalService
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        sessions.WorldOf(connectionId).Features.SurvivalRequests.SubmitSetRestingAsync(connectionId, rest);

    /// <inheritdoc/>
    public async ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary)
    {
        AuthoritativeWorld current = sessions.WorldOf(connectionId);
        WorldMutationOutcome outcome = await current.Features.SurvivalRequests.SubmitRespawnAsync(connectionId, mode).ConfigureAwait(false);
        if (outcome.Status == OpStatus.Ok &&
            mode == RespawnMode.Sanctuary &&
            current.WorldKind == WorldKind.Dungeon &&
            !ReferenceEquals(current, home))
        {
            _ = await journeys.TravelAsync(
                new WorldJourney(connectionId, home.WorldId, WorldTransferPurpose.Recall)
                {
                    Destination = home.DefaultSpawnWorldPosition,
                }).ConfigureAwait(false);
        }

        return outcome;
    }
}

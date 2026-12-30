// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Players;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;

namespace Carbon.Application.World;

/// <summary>Survival requests of whoever plays in any world: a player who wakes at a sanctuary out of a dungeon is taken home to it.</summary>
internal sealed class DungeonRecall(Func<ulong, SurvivalPlace> placeOf, IWorldJourneys journeys, string homeWorldId, Vector2 homeSpawn)
    : IWorldSurvivalService
{
    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        placeOf(connectionId).Requests.SubmitSetRestingAsync(connectionId, rest);

    /// <inheritdoc/>
    public async ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary)
    {
        SurvivalPlace current = placeOf(connectionId);
        WorldMutationOutcome outcome = await current.Requests.SubmitRespawnAsync(connectionId, mode).ConfigureAwait(false);
        if (outcome.Status == OpStatus.Ok &&
            mode == RespawnMode.Sanctuary &&
            current.IsDungeon &&
            current.WorldId != homeWorldId)
        {
            _ = await journeys.TravelAsync(
                new WorldJourney(connectionId, homeWorldId, WorldTransferPurpose.Recall)
                {
                    Destination = homeSpawn,
                }).ConfigureAwait(false);
        }

        return outcome;
    }
}

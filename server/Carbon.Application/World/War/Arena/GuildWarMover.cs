// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.War.Diplomacy;
using Carbon.Contracts.Common;
using Carbon.Maps.War;

namespace Carbon.Application.World.War.Arena;

/// <summary>Takes the fighters of a guild war to the battlefield and back (ADR-097). Runs outside every world's lock.</summary>
/// <param name="journeys">Moves the fighters.</param>
/// <param name="recruits">Who can be taken now.</param>
/// <param name="battlefield">The wars of the battlefield world, told of a move that did not happen.</param>
/// <param name="battlefieldId">The battlefield world.</param>
/// <param name="tileSize">Tile size of the battlefield.</param>
internal sealed class GuildWarMover(
    IWorldJourneys journeys,
    WarRecruits recruits,
    WarfieldService battlefield,
    string battlefieldId,
    float tileSize)
{
    public async Task RunAsync(GuildWarMove move)
    {
        bool arrived = false;
        try
        {
            if (move.Home is { } home)
            {
                if (string.Equals(journeys.WorldIdOf(move.ConnectionId), battlefieldId, StringComparison.OrdinalIgnoreCase))
                {
                    _ = await journeys.TravelAsync(
                        new WorldJourney(move.ConnectionId, home.WorldId, WorldTransferPurpose.War) { Destination = new Vector2(home.PositionX, home.PositionY) }).ConfigureAwait(false);
                }

                return;
            }

            if (recruits.CanGo(move.ConnectionId))
            {
                Vector2 camp = WarfieldLayout.GetCampCentre(move.Arena, move.Side, tileSize);
                WorldTransferOutcome transfer = await journeys.TravelAsync(
                    new WorldJourney(move.ConnectionId, battlefieldId, WorldTransferPurpose.War) { Destination = camp, WarMatchId = move.MatchId }).ConfigureAwait(false);
                arrived = transfer.Status == OpStatus.Ok;
            }
        }
        finally
        {
            if (move.Home is null && !arrived)
            {
                battlefield.WarArrivalFailed(move.MatchId, move.CharacterId, move.ConnectionId);
            }
        }
    }
}

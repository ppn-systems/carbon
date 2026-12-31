// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.World.Core.Spatial;
using Carbon.Contracts.Common;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Arenas;

/// <summary>
/// The one way into an arena world: takes a connection to a place there and answers whether they got there. A journey
/// that throws does not keep the next one from travelling. Call outside every world lock.
/// </summary>
internal sealed class ArenaEntry(IWorldJourneys journeys, string arenaWorldId, WorldTransferPurpose purpose, ILogger? logger)
{
    /// <returns>Whether the journey said they arrived, or they stand there although it threw.</returns>
    public async Task<bool> TryEnterAsync(ulong connectionId, Vector2 entry)
    {
        try
        {
            WorldTransferOutcome transfer = await journeys
                .TravelAsync(new WorldJourney(connectionId, arenaWorldId, purpose) { Destination = entry })
                .ConfigureAwait(false);
            return transfer.Status == OpStatus.Ok;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger?.LogError(ex, "Taking connection {ConnectionId} into world {WorldId} failed.", connectionId, arenaWorldId);
            return string.Equals(journeys.WorldIdOf(connectionId), arenaWorldId, StringComparison.OrdinalIgnoreCase);
        }
    }
}

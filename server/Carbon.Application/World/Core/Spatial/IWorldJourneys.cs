// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Core.Spatial;

/// <summary>Moves players between worlds and knows where each one is.</summary>
internal interface IWorldJourneys
{
    /// <summary>Takes a player out of their world and puts them into the target, or leaves them where they are.</summary>
    ValueTask<WorldTransferOutcome> TravelAsync(WorldJourney journey, CancellationToken ct = default);

    /// <summary>Says whether the connection's player may board the balloon on the tile to the target world.</summary>
    OpStatus CheckBalloon(ulong connectionId, string targetWorldId, int tileX, int tileY);

    /// <summary>The world holding the connection, or the starter default.</summary>
    string WorldIdOf(ulong connectionId);
}

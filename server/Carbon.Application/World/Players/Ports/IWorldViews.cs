// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

using Carbon.Simulation.ECS;
using Carbon.Simulation.Networking;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What of the world each client is told. Call under the world lock.</summary>
internal interface IWorldViews
{
    /// <summary>Starts telling the connection of the world.</summary>
    void Track(ulong connectionId);

    /// <summary>Stops telling the connection of the world.</summary>
    void Untrack(ulong connectionId);

    /// <summary>Starts a round of telling.</summary>
    void StartRound();

    /// <summary>Tells the connection what changed around its player.</summary>
    EntityDirtyMask ReplicateTo(ulong connectionId, ulong selfNetworkId, Entity self, Vector2 selfPosition, uint lastClientTick, ulong serverTick);
}

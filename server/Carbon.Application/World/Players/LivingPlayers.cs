// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players;

/// <summary>
/// Finds the player behind a connection who is known, alive and has a place in the world. Called only under the world
/// lock. What the refusal is called stays with the caller.
/// </summary>
internal sealed class LivingPlayers(PlayerRegistry players, WorldSimulation simulation)
{
    /// <summary>Gets that player and where they stand.</summary>
    public bool TryGet(ulong connectionId, [NotNullWhen(true)] out PlayerState? player, out Vector2 position)
    {
        if (!players.TryGetByConnection(connectionId, out player) || player.IsDead || !simulation.Entities.HasTransform(player.Entity))
        {
            player = null;
            position = default;
            return false;
        }

        position = simulation.Entities.GetTransform(player.Entity).Position;
        return true;
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Players;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Death;

/// <summary>What a player asks of their own body in one world.</summary>
internal sealed class SurvivalRequests(
    Lock gate,
    PlayerRegistry players,
    WorldSimulation simulation,
    PlayerRest rest,
    Respawn respawn,
    WorldCommandQueue commands) : IWorldSurvivalService, IWorldCommandHandler
{
    /// <inheritdoc/>
    public ReadOnlySpan<WorldCommandKind> Kinds => [WorldCommandKind.SetResting, WorldCommandKind.Respawn];

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        commands.SubmitAsync(WorldCommandKind.SetResting, connectionId, rest ? (ushort)1 : (ushort)0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary) =>
        commands.SubmitAsync(WorldCommandKind.Respawn, connectionId, (ushort)mode);

    /// <inheritdoc/>
    public WorldMutationOutcome Run(in WorldCommand command) => new(
        command.Kind == WorldCommandKind.SetResting
            ? this.TrySetResting(command.ConnectionId, command.Arg0 != 0)
            : this.TryRespawn(command.ConnectionId, (RespawnMode)command.Arg0),
        0);

    /// <summary>
    /// Starts resting or stands the player up (ADR-018). Runs synchronously; packet handlers queue it so it executes
    /// inside the tick.
    /// </summary>
    /// <returns><see cref="OpStatus.Ok"/>, or <see cref="OpStatus.Forbidden"/> when not in the world or dead.</returns>
    public OpStatus TrySetResting(ulong connectionId, bool resting)
    {
        lock (gate)
        {
            if (!players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !simulation.Entities.HasTransform(state.Entity) ||
                (simulation.Entities.HasHealth(state.Entity) && simulation.Entities.GetHealth(state.Entity).IsDead))
            {
                return OpStatus.Forbidden;
            }

            return rest.TrySetLocked(state, resting);
        }
    }

    /// <summary>
    /// Respawns a dead player at the sanctuary (free) or in-place (spending diamonds), with full health, mana, stamina and
    /// refilled needs. Synchronous form used by the tick and tests; handlers queue it (ADR-017).
    /// </summary>
    /// <returns>As <see cref="Respawn.StandUpLocked"/>, and <see cref="OpStatus.Forbidden"/> when not in the world.</returns>
    public OpStatus TryRespawn(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary)
    {
        if (!Enum.IsDefined(mode))
        {
            return OpStatus.Invalid;
        }

        lock (gate)
        {
            return players.TryGetByConnection(connectionId, out PlayerState? state) ? respawn.StandUpLocked(state, mode) : OpStatus.Forbidden;
        }
    }

    /// <summary>Gets whether the connection's player is dead and waiting to respawn.</summary>
    public bool IsPlayerDead(ulong connectionId)
    {
        lock (gate)
        {
            return players.TryGetByConnection(connectionId, out PlayerState? state) && state.IsDead;
        }
    }
}

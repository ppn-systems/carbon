// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Players.Departure;
using Carbon.Application.World.Players.Ports;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Events;

namespace Carbon.Application.World.Players.Linger;

/// <summary>Cuts a player who lingers (ADR-124) off from their connection.</summary>
internal sealed class LingerDetach(
    ITradeExits trade,
    IDuelExits duels,
    ISleepEnd rest,
    IMealStop meals,
    WorldSimulation simulation,
    ConnectionRelease release,
    ChunkWorld2D chunkWorld)
{
    /// <summary>Cuts the player off from <paramref name="connectionId"/> while it is still registered under it.</summary>
    // ADR-124 D5/D7: what belongs to the connection ends now; the character stays as it stands.
    public void DetachLocked(PlayerState state, ulong connectionId, ulong lingerId)
    {
        trade.RemovePlayerLocked(connectionId);
        duels.RemovePlayerLocked(connectionId); // Only an invitation can be open: a fighter never lingers.
        rest.WakeLocked(state);
        state.PendingDirection = default;
        state.HasPendingInput = false;
        state.IsPendingSprint = false;
        state.IsPendingJump = false;
        state.HasPendingAttack = false;
        state.PendingPickupLootId = 0UL;
        meals.StopLocked(state, MealInterruptReason.Cancelled);
        if (simulation.Entities.HasVelocity(state.Entity))
        {
            simulation.Entities.GetVelocity(state.Entity).Linear = default;
            simulation.MarkDirty(state.Entity, EntityDirtyMask.Velocity);
        }

        release.ReleaseLocked(state, connectionId);
        chunkWorld.UpdateAroundPosition(
            simulation.Entities.GetTransform(state.Entity).Position,
            chunkRadius: WorldDefaults.StreamChunkRadius,
            evictionRadius: 8,
            stream: lingerId);
    }
}

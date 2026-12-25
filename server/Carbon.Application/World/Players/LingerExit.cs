// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Duels;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Needs;
using Carbon.Application.World.PlayerTrade;
using Carbon.Maps.Streaming;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;
using Carbon.Survival.Events;
using Carbon.Survival.Systems;

namespace Carbon.Application.World.Players;

/// <summary>What the linger of ADR-124 does to a player: cuts them off from their connection, or removes them at last.</summary>
internal sealed class LingerExit(
    PlayerDepartureService departure,
    PlayerTradeService trade,
    DuelService duels,
    SurvivalService survival,
    WorldSimulation simulation,
    ConnectionRelease release,
    ChunkWorld2D chunkWorld) : ILingerHost
{
    /// <inheritdoc/>
    public void Remove(ulong connectionId) => _ = departure.RemoveLocked(connectionId);

    /// <inheritdoc/>
    // ADR-124 D5/D7: what belongs to the connection ends now; the character stays as it stands.
    public void Detach(PlayerState state, ulong connectionId, ulong lingerId)
    {
        trade.RemovePlayerLocked(connectionId);
        duels.RemovePlayerLocked(connectionId); // Only an invitation can be open: a fighter never lingers.
        survival.WakeLocked(state);
        state.PendingDirection = default;
        state.HasPendingInput = false;
        state.IsPendingSprint = false;
        state.IsPendingJump = false;
        state.HasPendingAttack = false;
        state.PendingPickupLootId = 0UL;
        state.Build.Clear();
        state.Fishing = default;
        _ = EatActionSystem.CancelEat(simulation, state.Entity, MealInterruptReason.Cancelled);
        state.EatingSlot = -1;
        if (simulation.Entities.HasVelocity(state.Entity))
        {
            simulation.Entities.GetVelocity(state.Entity).Linear = default;
            simulation.MarkDirty(state.Entity, EntityDirtyMask.Velocity);
        }

        release.ReleaseLocked(connectionId);
        chunkWorld.UpdateAroundPosition(
            simulation.Entities.GetTransform(state.Entity).Position,
            chunkRadius: AuthoritativeWorld.StreamChunkRadius,
            evictionRadius: 8,
            stream: lingerId);
    }
}

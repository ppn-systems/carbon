// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Application.World.Core.Spatial;
using Carbon.Application.World.Players.Ports;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.Networking;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Players.Activities;

/// <summary>
/// Those whose one life ended and who only look on (ADR-202 D11): they fly through the world, nothing sees or counts
/// them, and no step of the tick that is for the living reaches them.
/// </summary>
internal sealed class Spectators(
    WorldSimulation simulation,
    PlayerRegistry players,
    SpatialAoiTracker visibility,
    IPetWithdrawal pets,
    IFallenBodies body,
    SpectatorRoll roll)
{
    public void EnterLocked(PlayerState state)
    {
        body.LayDownLocked(state);
        body.LetGoLocked(state, simulation.Entities.GetTransform(state.Entity).Position);
        pets.RemoveLocked(state);
        this.FlyLocked(state);
        visibility.Hide(state.Session.PlayerNetworkId);
        players.Withdraw(state);
        roll.Add(state.Session.ConnectionId);
    }

    /// <summary>Forgets a character that left the world, or whose connection did.</summary>
    public void LeaveLocked(PlayerState state, ulong connectionId)
    {
        if (state.IsSpectator)
        {
            visibility.Reveal(state.Session.PlayerNetworkId);
            roll.Remove(connectionId);
        }
    }

    private void FlyLocked(PlayerState state)
    {
        simulation.Entities.SetComponent(state.Entity, new CreativeModeComponent(IsFlying: true));
        if (simulation.Entities.HasCollider(state.Entity))
        {
            simulation.Entities.SetCollider(state.Entity, CreativeBody.ColliderFor(simulation.Entities.GetCollider(state.Entity), flying: true));
        }

        JumpComponent jump = simulation.Entities.TryGetComponent(state.Entity, out JumpComponent standing) ? standing : default;
        if (CreativeBody.TryAdjustJump(ref jump, flying: true))
        {
            simulation.Entities.SetComponent(state.Entity, in jump);
        }

        if (simulation.Entities.HasVelocity(state.Entity))
        {
            simulation.Entities.SetVelocity(state.Entity, new Velocity2D(Vector2.Zero));
            simulation.MarkDirty(state.Entity, EntityDirtyMask.Velocity);
        }
    }
}

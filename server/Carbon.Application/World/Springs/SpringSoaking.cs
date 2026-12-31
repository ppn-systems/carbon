// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Needs;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Steps;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Player;
using Carbon.Maps.Landmarks.Places;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Springs;

/// <summary>
/// The soak in a hot spring (ADR-213 D3): a player on foot who stands still in the water long enough is rested, loses
/// frostbite and takes the spring's warmth. Counted on the tick, any number at once; call under the world lock.
/// </summary>
internal sealed class SpringSoaking(
    PlayerRegistry players,
    WorldSimulation simulation,
    ChunkWorld2D chunkWorld,
    PlayerVehicles vehicles,
    OutboundTickBuffer outbound,
    SoakClock time,
    SpringEase ease) : IBlowBreaks
{
    /// <summary>How long a bather stands still.</summary>
    public const uint Seconds = 10;

    // World units a body may sway without having stepped or been pushed.
    private const float Sway = 0.5f;

    /// <summary>Starts, breaks and finishes the soaks. Runs once per tick, after movement and blows.</summary>
    public void StepLocked()
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in players.Everyone)
        {
            this.StepLocked(pair.Value);
        }
    }

    /// <summary>A blow starts the count anew.</summary>
    public void BreakLocked(PlayerState state)
    {
        if (state.Soak is not { } soak)
        {
            return;
        }

        state.Soak = null;
        if (!soak.IsDone)
        {
            this.Tell(state, 0U);
        }
    }

    private void StepLocked(PlayerState state)
    {
        if (!this.IsBathing(state, out Vector2 position) ||
            (state.Soak is { } held && Vector2.DistanceSquared(position, held.Origin) > Sway * Sway))
        {
            this.BreakLocked(state);
            return;
        }

        if (state.Soak is not { } soak)
        {
            state.Soak = new SpringSoak(position, time.Clock.CurrentTick + (Seconds * time.TickRate), IsDone: false);
            this.Tell(state, Seconds * 1000U);
        }
        else if (!soak.IsDone && time.Clock.CurrentTick >= soak.EndTick)
        {
            state.Soak = soak with { IsDone = true };
            ease.GiveLocked(state);
            this.Tell(state, 0U);
        }
    }

    private bool IsBathing(PlayerState state, out Vector2 position)
    {
        position = default;
        if (state.IsDead || state.Bout is DuelFighter || state.IsCreativeFlying || vehicles.IsAboard(state) || vehicles.IsRiding(state) ||
            !simulation.Entities.HasTransform(state.Entity) || BodyMotion.IsMoving(simulation, state))
        {
            return false;
        }

        position = simulation.Entities.GetTransform(state.Entity).Position;
        float feet = simulation.Entities.HasCollider(state.Entity) ? simulation.Entities.GetCollider(state.Entity).Radius : 0f;
        return SpringPool.IsBathing(chunkWorld, position + new Vector2(0f, feet));
    }

    private void Tell(PlayerState state, uint milliseconds) =>
        outbound.Pending.Soaks.Add(new OutboundSoak(state.Session.ConnectionId, milliseconds));
}

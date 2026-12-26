// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Application.World.Duels;
using Carbon.Application.World.Players;
using Carbon.Contracts.Maps;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Acts;

/// <summary>How a player was when they began to hold still.</summary>
/// <param name="Origin">Where they stood.</param>
/// <param name="Health">Their health at the last look; losing any since then disturbs.</param>
/// <param name="LastBlow">The tick of the last blow taken or dealt when they began; a later one disturbs.</param>
/// <param name="Riding">Whether they rode then.</param>
internal readonly record struct Quiet(Vector2 Origin, float Health, ulong LastBlow, bool Riding);

/// <summary>
/// What breaks an act that asks a player to hold still, a prayer (ADR-126) or a journey (ADR-187): death, a duel, a blow
/// or damage, moving and getting on a mount. Call under the world lock.
/// </summary>
internal sealed class StillnessCheck(WorldSimulation simulation, Func<PlayerState, bool> isRiding, float breakDistance)
{
    /// <summary>Gets whether the player is on a mount.</summary>
    public bool IsRiding(PlayerState state) => isRiding(state);

    /// <summary>Takes down how the player is now; false for one with no body.</summary>
    public bool TryBegin(PlayerState state, out Quiet quiet)
    {
        if (!simulation.Entities.HasTransform(state.Entity) || !simulation.Entities.HasHealth(state.Entity))
        {
            quiet = default;
            return false;
        }

        quiet = new Quiet(
            simulation.Entities.GetTransform(state.Entity).Position,
            simulation.Entities.GetHealth(state.Entity).Current,
            state.LastCombatDamageTick,
            isRiding(state));
        return true;
    }

    /// <summary>
    /// Says what disturbed the player since <paramref name="quiet"/> was taken, and moves it on to this look: a heal must
    /// not hide a later, smaller hit.
    /// </summary>
    public JourneyStop Disturbance(PlayerState state, ref Quiet quiet)
    {
        if (state.IsDead)
        {
            return JourneyStop.Died;
        }

        if (state.Bout is DuelFighter)
        {
            return JourneyStop.Duel;
        }

        if (!simulation.Entities.HasTransform(state.Entity) || !simulation.Entities.HasHealth(state.Entity))
        {
            return JourneyStop.Unavailable;
        }

        float health = simulation.Entities.GetHealth(state.Entity).Current;
        if (health < quiet.Health || state.LastCombatDamageTick != quiet.LastBlow)
        {
            return JourneyStop.Struck;
        }

        if (Vector2.DistanceSquared(simulation.Entities.GetTransform(state.Entity).Position, quiet.Origin) > breakDistance * breakDistance)
        {
            return JourneyStop.Moved;
        }

        if (!quiet.Riding && isRiding(state))
        {
            return JourneyStop.Mounted;
        }

        quiet = quiet with { Health = health };
        return JourneyStop.None;
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Spawning;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Networking.Core.Entities;

/// <summary>
/// The age of an arrival the client plays (ADR-134). It starts only for an actor whose first spawn says it is arriving,
/// runs on the client's clock, and never lags far behind the simulation: once the server says the arrival is over, the
/// picture has a tenth of a second left.
/// </summary>
internal static class ArrivalClock
{
    /// <summary>The age of an actor first seen with <paramref name="effects"/>; infinity plays nothing.</summary>
    public static float Start(ActorVisualEffectMask effects) =>
        (effects & ActorVisualEffectMask.Arriving) != 0 ? 0f : float.PositiveInfinity;

    /// <summary>The age after the server last described the actor with <paramref name="effects"/>.</summary>
    public static float Told(float seconds, MonsterRank rank, ActorVisualEffectMask effects)
    {
        float left = MonsterArrival.SecondsOf(rank) - ArrivalBeats.CatchUpSeconds;
        return (effects & ActorVisualEffectMask.Arriving) == 0 && seconds < left ? left : seconds;
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Entities.Presence;
using Carbon.Primitives.Time;

namespace Carbon.Creatures.Spawning;

/// <summary>How long a monster that is born in sight takes to arrive (ADR-134): the server holds it, the client draws it.</summary>
public static class MonsterArrival
{
    /// <summary>Seconds an ordinary newcomer takes.</summary>
    public const float Seconds = 0.6f;

    /// <summary>Seconds a boss takes.</summary>
    public const float BossSeconds = 2f;

    /// <summary>Gets the seconds a newcomer of <paramref name="rank"/> takes.</summary>
    public static float SecondsOf(MonsterRank rank) => rank == MonsterRank.Boss ? BossSeconds : Seconds;

    /// <summary>Gets the ticks a newcomer of <paramref name="rank"/> takes at <paramref name="tickRate"/> ticks a second.</summary>
    public static uint TicksOf(MonsterRank rank, int tickRate) => (uint)SimulationTicks.Nearest(SecondsOf(rank), tickRate);
}

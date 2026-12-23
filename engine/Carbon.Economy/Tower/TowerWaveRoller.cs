// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Primitives.Random;

namespace Carbon.Economy.Tower;

/// <summary>Random stream of a floor's wave, keyed by the server secret so no client can foresee it (ADR-026, ADR-095 D6).</summary>
public static class TowerWaveRoller
{
    /// <summary>Creates the stream of one floor of one run.</summary>
    public static DeterministicRandom CreateRandom(GameplayKey key, ulong tick, ulong run, ulong floor) =>
        key.CreateRandom(GameplayDomain.Tower, tick, run, floor);
}

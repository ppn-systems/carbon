// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Core;
using Carbon.Application.World.Entropy;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Pets.Taming;

/// <summary>The roll of one offer of bait, from the server's secret entropy (ADR-026).</summary>
internal sealed class TameRoll(GameplayEntropy entropy, IWorldClock clock)
{
    /// <summary>A number in [0, 1) for this player now.</summary>
    public float Roll(ulong playerNetworkId)
    {
        DeterministicRandom rng = entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.PetTaming, clock.CurrentTick, playerNetworkId);
        return rng.NextFloat();
    }
}

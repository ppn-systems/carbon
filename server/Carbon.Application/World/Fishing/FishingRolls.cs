// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Fishing;

/// <summary>The generators of fishing (ADR-083), keyed with the secret key. The one owner of the draw counter.</summary>
internal sealed class FishingRolls(GameplayEntropy entropy, IWorldClock clock)
{
    private ulong _nonce;

    /// <summary>A generator of its own for one decision about one fisher. Call under the world lock.</summary>
    public DeterministicRandom NextLocked(ulong ownerId) =>
        entropy.KeyAt(clock.CurrentTick).CreateRandom(GameplayDomain.Fishing, clock.CurrentTick, ownerId, ++_nonce);
}

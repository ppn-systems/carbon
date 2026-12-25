// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Maps.Data;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Treasure;

/// <summary>
/// The generators of treasure (ADR-088), keyed with the secret key. The one owner of the draw counter, which every roll of
/// a hunt and of a map shares: their order is part of what a world does.
/// </summary>
internal sealed class TreasureRolls(GameplayEntropy entropy, IWorldClock clock)
{
    private ulong _nonce;

    /// <summary>The secret key of now, which every generator here is created from (ADR-026).</summary>
    public GameplayKey Key => entropy.KeyAt(clock.CurrentTick);

    /// <summary>A generator of its own for one decision about one owner. Call under the world lock.</summary>
    public DeterministicRandom NextLocked(GameplayKey key, ulong ownerId) =>
        key.CreateRandom(GameplayDomain.Treasure, clock.CurrentTick, ownerId, ++_nonce);

    /// <summary>The generator of one filling of a chest: the fill time is in the key, so two fills roll apart (ADR-126 D4).</summary>
    public static DeterministicRandom ForChest(GameplayKey key, int tileX, int tileY, long filledAtUnixMs) =>
        key.CreateRandom(GameplayDomain.Treasure, (ulong)filledAtUnixMs, (ulong)Chunk2D.PackKey(tileX, tileY));
}

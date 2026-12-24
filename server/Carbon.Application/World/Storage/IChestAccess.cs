// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Storage;

/// <summary>What one chest tile resolves to: its pairing and each half's chunk and stored state.</summary>
/// <param name="Pair">Single chest or double chest.</param>
/// <param name="PrimaryDelta">Chunk of the primary half.</param>
/// <param name="Primary">Stored state of the primary half; <see langword="null"/> when nothing was ever put in it.</param>
/// <param name="SecondaryDelta">Chunk of the second half of a double chest, else <see langword="null"/>.</param>
/// <param name="Secondary">Stored state of the second half; <see langword="null"/> when nothing was ever put in it.</param>
internal readonly record struct ChestHalves(
    ChestPair Pair, ChunkDelta PrimaryDelta, ChestState? Primary, ChunkDelta? SecondaryDelta, ChestState? Secondary);

/// <summary>
/// What <see cref="NearbyChests"/> needs of <see cref="ChestService"/>, which alone decides who may have a chest's contents
/// and writes them. Call under the world lock.
/// </summary>
internal interface IChestAccess
{
    /// <summary>Gets how many chest tiles hold something.</summary>
    int StockedCount { get; }

    /// <summary>Enumerates the chest tiles that hold something, packed as x in the high half and y in the low.</summary>
    HashSet<long>.Enumerator Stocked();

    /// <summary>
    /// Whether the player may draw from the tile without opening it: a wooden chest that is theirs to open, not a faction's
    /// or the guild's, and not open by another player.
    /// </summary>
    bool MayDrawFrom(ulong connectionId, ulong actorId, int tileX, int tileY);

    /// <summary>Resolves a wooden chest tile to its halves; <see langword="false"/> when its chunk holds nothing.</summary>
    bool TryGetHalves(int tileX, int tileY, out ChestHalves halves);

    /// <summary>
    /// Writes the halves given, marks their chunks for saving and tells whoever has either half open.
    /// <see langword="null"/> leaves a half as it is.
    /// </summary>
    void Store(in ChestHalves halves, ChestState? primary, ChestState? secondary);
}

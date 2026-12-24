// Copyright (c) 2026 PPN Systems. All rights reserved.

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

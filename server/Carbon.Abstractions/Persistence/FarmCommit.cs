// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// One flush of a world whose farm plots changed: the plot rows, the chunk deltas holding the plots and the characters
/// that paid for or picked a crop are written together or not at all (ADR-103 D9).
/// </summary>
/// <param name="WorldId">World the plots belong to.</param>
/// <param name="Plots">Rows to insert or update.</param>
/// <param name="Removed">Tiles whose rows are deleted.</param>
/// <param name="Chunks">Chunk deltas to upsert.</param>
/// <param name="Characters">Character rows to update.</param>
public sealed record FarmCommit(
    string WorldId,
    IReadOnlyList<FarmPlotRecord> Plots,
    IReadOnlyList<(int TileX, int TileY)> Removed,
    IReadOnlyList<ChunkDeltaRecord> Chunks,
    IReadOnlyList<CharacterRecord> Characters);

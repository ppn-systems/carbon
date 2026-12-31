// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.Persistence.World;

namespace Carbon.Abstractions.Persistence;

/// <summary>
/// The rows of a world's save that belong together and are written together or not at all: farm plots, the chunk deltas
/// holding chests and plots, the characters that exchanged something with them (ADR-103 D9) and the bounty boards that paid
/// some of those characters (ADR-175 D7).
/// </summary>
/// <param name="WorldId">World the plots belong to.</param>
/// <param name="Plots">Plot rows to insert or update.</param>
/// <param name="Removed">Tiles whose plot rows are deleted.</param>
/// <param name="Chunks">Chunk deltas to upsert.</param>
/// <param name="Characters">Character rows to update.</param>
/// <param name="Boards">Bounty boards to save, each of a character in <paramref name="Characters"/>.</param>
public sealed record WorldRowsCommit(
    string WorldId,
    IReadOnlyList<FarmPlotRecord> Plots,
    IReadOnlyList<(int TileX, int TileY)> Removed,
    IReadOnlyList<ChunkDeltaRecord> Chunks,
    IReadOnlyList<CharacterRecord> Characters,
    IReadOnlyList<BountyBoardRecord> Boards);

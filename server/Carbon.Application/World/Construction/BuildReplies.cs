// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Construction;

/// <summary>How a build result is answered to the player who asked.</summary>
internal static class BuildReplies
{
    /// <summary>Converts a build result into the command outcome: the revision is told only on success.</summary>
    public static WorldMutationOutcome ToOutcome(in BuildMutationOutcome result, uint revision) =>
        new(result.ToOpStatus(), result.IsSuccess ? revision : 0U);

    /// <summary>The same with the revision of the chunk holding the tile.</summary>
    public static WorldMutationOutcome ToOutcome(ChunkWorld2D chunkWorld, in BuildMutationOutcome result, int tileX, int tileY) =>
        ToOutcome(in result, RevisionAt(chunkWorld, tileX, tileY));

    /// <summary>Gets the delta revision of the chunk holding the tile (0 when unmodified).</summary>
    public static uint RevisionAt(ChunkWorld2D chunkWorld, int tileX, int tileY) =>
        chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null
            ? delta.Revision
            : 0U;
}

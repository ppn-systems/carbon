// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Data;

namespace Carbon.Maps.Generators.Stages;

/// <summary>
/// A step that decorates a whole chunk once its terrain is known: landmarks, props, and future layers such
/// as caves, roads or ore bodies. Stages run in registration order.
/// </summary>
public interface IChunkStage
{
    /// <summary>Adds this stage's content to the chunk.</summary>
    /// <param name="chunk">The chunk, terrain already set.</param>
    /// <param name="context">The chunk's coordinates and tile samples.</param>
    void Populate(Chunk2D chunk, ChunkContext context);
}

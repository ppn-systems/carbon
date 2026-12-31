// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Abstractions.World.Ports;

/// <summary>The chunks that have to be drawn again since they were last drained.</summary>
public interface IChunkChanges
{
    /// <summary>Drains chunk coordinates invalidated by incoming network prop/structure/delta updates.</summary>
    void DrainDirtyChunks(List<(int ChunkX, int ChunkY)> destination);

    /// <summary>
    /// Drains what live changes altered: chunks whose map picture changed, chunks whose terrain mesh, and no
    /// neighbour's, has to be baked again, and those of the latter in which a drawn tile itself changed.
    /// </summary>
    void DrainChangedChunks(List<(int ChunkX, int ChunkY)> maps, List<(int ChunkX, int ChunkY)> meshes, List<(int ChunkX, int ChunkY)> tiles)
    {
    }
}

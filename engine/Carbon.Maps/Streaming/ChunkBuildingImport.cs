// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Makes what stands in a chunk what a delta says: the pieces, the marks that keep tiles open to the sky, the sites and
/// the records. No change is announced, so nothing is written back into the delta; only the floors beneath are told, through the
/// <see cref="RecordBook"/>, to the decks. The caller holds the world lock.
/// </summary>
internal sealed class ChunkBuildingImport(BuildingGrid grid, SiteBook sites, RecordBook records)
{
    public void Apply(int chunkX, int chunkY, BuildingChanges changes)
    {
        this.ApplyPieces(chunkX, chunkY, changes.Structures);
        this.ApplyMarks(chunkX, chunkY, changes.NoRoofTiles);

        sites.ApplyChunk(chunkX, chunkY, changes.Sites);
        records.ApplyChunk(chunkX, chunkY, changes.StructureRecords);
    }

    internal void ApplyMarks(int chunkX, int chunkY, IReadOnlyCollection<int> noRoof)
    {
        // Read first: the import replaces the marks of the whole chunk, the same ones over again included.
        this.NoteMarks(chunkX, chunkY, noRoof);
        if (grid.Roofs.ImportMarks(chunkX, chunkY, noRoof))
        {
            grid.ForgetAnswers();
        }
    }

    // Touches the plan where a tile is marked and will not be, or the other way round.
    private void NoteMarks(int chunkX, int chunkY, IReadOnlyCollection<int> noRoof)
    {
        Span<bool> marked = stackalloc bool[Chunk2D.Size * Chunk2D.Size];
        foreach (int index in noRoof)
        {
            if ((uint)index < (uint)marked.Length)
            {
                marked[index] = true;
            }
        }

        for (int i = 0; i < marked.Length; i++)
        {
            int x = (chunkX * Chunk2D.Size) + (i % Chunk2D.Size);
            int y = (chunkY * Chunk2D.Size) + (i / Chunk2D.Size);
            if (grid.Roofs.IsNoRoofAt(x, y) != marked[i])
            {
                grid.TouchPlan(x, y);
            }
        }
    }

    // Stitches the walls along the chunk boundary as well.
    internal void ApplyPieces(int chunkX, int chunkY, IReadOnlyDictionary<int, StructureTile> pieces)
    {
        if (pieces.Count == 0 && !grid.Pieces.HasPiecesInChunk(chunkX, chunkY))
        {
            return;
        }

        this.TouchLayout(chunkX, chunkY);
        grid.ForgetAnswers();
        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;

        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                bool stands = pieces.TryGetValue((ly * Chunk2D.Size) + lx, out StructureTile incoming) && incoming.IsOccupied;
                StructureTile now = stands ? incoming : StructureTile.Empty;
                grid.NotePlan(baseX + lx, baseY + ly, in now);
                grid.Pieces.Put(baseX + lx, baseY + ly, in now);
                grid.Tell(baseX + lx, baseY + ly, in now);
            }
        }

        for (int ly = -1; ly <= Chunk2D.Size; ly++)
        {
            for (int lx = -1; lx <= Chunk2D.Size; lx++)
            {
                _ = grid.Joints.TryJoin(baseX + lx, baseY + ly, out _);
            }
        }
    }

    private void TouchLayout(int chunkX, int chunkY)
    {
        const int cellsPerSide = Chunk2D.Size >> BuildingGrid.LayoutCellShift;
        for (int cellY = 0; cellY < cellsPerSide; cellY++)
        {
            for (int cellX = 0; cellX < cellsPerSide; cellX++)
            {
                grid.Layout.Touch((chunkX * cellsPerSide) + cellX, (chunkY * cellsPerSide) + cellY);
            }
        }
    }
}

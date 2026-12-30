// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Grounds;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Data;
using Carbon.Maps.Farming;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Defence;

/// <summary>
/// What a restart does to saved raids (ADR-096 D8): everything they broke is built again, and a raid that was running is
/// cancelled with its war horn owed to the blower. Call under the world lock, once, after the chunks are read.
/// </summary>
internal sealed class RaidRecovery(ChunkWorld2D chunkWorld, DefenceGrounds grounds, RaidRuins ruins, RaidMarks marks, OwedHorns horns)
{
    /// <summary>Cancels the saved raids. Returns the tiles of the farm plots and sprinklers built again.</summary>
    public List<(int X, int Y)> CancelSavedLocked()
    {
        List<(int X, int Y)> broken = [];
        List<(int X, int Y, DefenceMark Mark)> saved = [];
        this.Read(broken, saved);

        // The plot rows are not read in yet (ADR-113 D4): following the footprint would give each rebuilt plot an empty one.
        List<(int X, int Y)> plots = [];
        foreach ((int x, int y) in broken)
        {
            bool plot = grounds.TryGetRuin(x, y, out DefenceRuin? ruin) && FarmingRules.IsFarmStructure(ruin!.Type);
            if (ruins.Rebuild(x, y, followFootprint: false) && plot)
            {
                plots.Add((x, y));
            }
        }

        foreach ((int x, int y, DefenceMark was) in saved)
        {
            DefenceMark mark = was.AfterRestart();
            marks.Set(x, y, in mark);
            if (mark.IsHornOwed)
            {
                horns.Add(x, y, mark.OwnerId);
            }
        }

        return plots;
    }

    // Taken before anything is changed: rebuilding edits what is read here.
    private void Read(List<(int X, int Y)> broken, List<(int X, int Y, DefenceMark Mark)> saved)
    {
        ReadOnlySpan<ChunkDelta> deltas = chunkWorld.Deltas;
        foreach (ChunkDelta delta in deltas)
        {
            foreach (int key in delta.Battle.Ruins.Keys)
            {
                broken.Add(((delta.ChunkX * Chunk2D.Size) + (key % Chunk2D.Size), (delta.ChunkY * Chunk2D.Size) + (key / Chunk2D.Size)));
            }

            foreach (KeyValuePair<(int Index, ulong OwnerId), DefenceMark> mark in delta.Battle.DefenceMarks)
            {
                saved.Add((
                    (delta.ChunkX * Chunk2D.Size) + (mark.Key.Index % Chunk2D.Size),
                    (delta.ChunkY * Chunk2D.Size) + (mark.Key.Index / Chunk2D.Size),
                    mark.Value));
            }
        }
    }
}

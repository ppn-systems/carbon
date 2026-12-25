// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Persistence;
using Carbon.Maps.Building.Defence;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Defence;

/// <summary>
/// The raid marks of guard post tiles by owner (ADR-096 D7, D8): the only writer of the marks of the chunk deltas, which
/// it mirrors so that no lookup scans them. Call under the world lock.
/// </summary>
internal sealed class RaidMarks(ChunkWorld2D chunkWorld, WorldPersistenceFlusher flusher, DefenceGrounds grounds, DefenceRules rules)
{
    private readonly Dictionary<(int X, int Y, ulong OwnerId), DefenceMark> _marks = new();

    /// <summary>Puts a mark on the tile, for this run and for the store.</summary>
    public void Set(int tileX, int tileY, in DefenceMark mark)
    {
        _marks[(tileX, tileY, mark.OwnerId)] = mark;
        if (chunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY), out ChunkDelta? delta) && delta is not null)
        {
            delta.Battle.SetDefenceMark(Chunk2D.ToLocalCoord(tileX), Chunk2D.ToLocalCoord(tileY), in mark);
            flusher.MarkTileDirty(tileX, tileY);
        }
    }

    /// <summary>Gets the mark of an owner on a tile that has one.</summary>
    public DefenceMark Of(int tileX, int tileY, ulong ownerId) => _marks[(tileX, tileY, ownerId)];

    /// <summary>Finds a plot overlapping this post that still rests from a raid on a linked owner.</summary>
    public bool TryFindCooling(int postX, int postY, ulong ownerId, ulong tick, out ulong untilTick)
    {
        foreach (KeyValuePair<(int X, int Y, ulong OwnerId), DefenceMark> mark in _marks)
        {
            if (mark.Value.IsCoolingAt(tick) && grounds.AreLinked(mark.Key.OwnerId, ownerId) &&
                DefencePlots.Overlap(rules, postX, postY, mark.Key.X, mark.Key.Y))
            {
                untilTick = mark.Value.CooldownUntilTick;
                return true;
            }
        }

        untilTick = 0UL;
        return false;
    }
}

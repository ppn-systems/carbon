// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming.Changes;

namespace Carbon.Maps.Streaming.PropEditing;

/// <summary>
/// Brings back the props that wait for a time of the real clock (ADR-194 D10), so that they come back after the same
/// wait whether the server ran through it or not.
/// </summary>
public sealed class PropRestoring
{
    private readonly Lock _gate;
    private readonly ChunkDeltaStore _deltas;
    private readonly ChunkStreamer _streamer;
    private readonly TakenGround _taken;
    private readonly List<ChunkDelta> _dueChunks = [];
    private readonly List<int> _due = [];

    internal PropRestoring(Lock gate, ChunkDeltaStore deltas, ChunkStreamer streamer, TakenGround taken)
    {
        _gate = gate;
        _deltas = deltas;
        _streamer = streamer;
        _taken = taken;
    }

    /// <summary>Has the broken prop on a world tile come back at <paramref name="atUnixMs"/>.</summary>
    public void Schedule(int tileX, int tileY, long atUnixMs)
    {
        (int cx, int cy, int lx, int ly) = ChunkTile.Of(tileX, tileY);
        lock (_gate)
        {
            _deltas.GetOrAdd(cx, cy).Props.Restores.Schedule(lx, ly, atUnixMs);
        }
    }

    /// <summary>
    /// Restores every prop whose time has come, unless its tile is built on, stood on or has a player within
    /// <paramref name="watchedTiles"/>: such a prop is tried again at the next call. Allocation-free once the lists have
    /// capacity.
    /// </summary>
    /// <returns>The number of props that came back.</returns>
    public int ProcessDue(
        long nowUnixMs,
        int watchedTiles,
        Func<int, int, bool> isTileBlocked,
        Func<int, int, int, bool> isTileWatched,
        List<(int TileX, int TileY, float Durability)> restored)
    {
        ArgumentNullException.ThrowIfNull(isTileBlocked);
        ArgumentNullException.ThrowIfNull(isTileWatched);
        ArgumentNullException.ThrowIfNull(restored);
        int count = 0;
        lock (_gate)
        {
            _deltas.CollectDue(_deltas.Restores, PropRestores.TimeOf(nowUnixMs), _dueChunks);
            for (int i = 0; i < _dueChunks.Count; i++)
            {
                ChunkDelta delta = _dueChunks[i];
                _due.Clear();
                delta.Props.Restores.CollectDue(nowUnixMs, _due);
                for (int k = 0; k < _due.Count; k++)
                {
                    int key = _due[k];
                    int tileX = (delta.ChunkX * Chunk2D.Size) + (key & Chunk2D.SizeMask);
                    int tileY = (delta.ChunkY * Chunk2D.Size) + (key >> Chunk2D.SizeBits);
                    if (_taken.IsTaken(tileX, tileY) || isTileBlocked(tileX, tileY) ||
                        isTileWatched(tileX, tileY, watchedTiles) || !delta.Props.CompleteRespawn(key))
                    {
                        continue;
                    }

                    restored.Add((tileX, tileY, this.StandAgain(delta, key)));
                    count++;
                }

                delta.Props.Restores.ReportEarliest();
            }
        }

        return count;
    }

    // A chunk that is not resident is generated whole when it next loads; a resident one is changed in place.
    private float StandAgain(ChunkDelta delta, int key)
    {
        if (!_streamer.TryGet(delta.ChunkX, delta.ChunkY, out Chunk2D? chunk) || chunk is null)
        {
            return 0f;
        }

        int index = chunk.Props.FindIndexAt(key & Chunk2D.SizeMask, key >> Chunk2D.SizeBits);
        if (index < 0)
        {
            return 0f;
        }

        MapProp prop = chunk.Props[index];
        PropDestructibility whole = prop.Destructibility with { CurrentDurability = prop.Destructibility.MaxDurability, IsDestroyed = false };
        chunk.Props.Set(index, prop with { Destructibility = whole, GrowthStage = TreeGrowthStage.Mature });
        return whole.CurrentDurability;
    }
}

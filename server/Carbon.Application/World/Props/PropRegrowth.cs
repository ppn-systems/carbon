// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Core;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Carbon.Maps.Streaming.PropEditing;

namespace Carbon.Application.World.Props;

/// <summary>Trees and props that grow back (ADR-040): once a second, what is due comes back. Call under the world lock.</summary>
internal sealed class PropRegrowth
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;
    private readonly PropChangeNotice _notice;
    private readonly Action<int, int> _markTileDirty;
    private readonly Func<int, int, bool> _isBlocked;
    private readonly Func<int, int, int, bool> _isWatched;
    private readonly List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> _respawned = new(16);

    public PropRegrowth(
        ChunkWorld2D chunkWorld, WorldTables tables, IWorldClock clock, ushort tickRate, TilePresence presence, PropChangeNotice notice,
        Action<int, int> markChunkDirty)
    {
        ArgumentNullException.ThrowIfNull(presence);
        _chunkWorld = chunkWorld;
        _tables = tables;
        _clock = clock;
        _tickRate = tickRate;
        _notice = notice;
        _markTileDirty = markChunkDirty;
        _isBlocked = presence.IsStoodOn;
        _isWatched = presence.IsNear;
    }

    /// <summary>Once a second, brings back the props that are due and stages them for those who see them.</summary>
    public void StepLocked()
    {
        if ((_clock.CurrentTick % _tickRate) != 0UL)
        {
            return;
        }

        _respawned.Clear();
        if (_chunkWorld.PropEdits.Regrowth.ProcessPropRespawns(_clock.CurrentTick, _tables.PropRegrowth, _tickRate, _isBlocked, _isWatched, _respawned) == 0)
        {
            return;
        }

        this.TellRespawned();
    }

    /// <summary>Brings back and grows what a stretch that was not ticked allows (ADR-200 D9).</summary>
    public void PassLocked(ulong ticks)
    {
        List<(int ChunkX, int ChunkY)> waited = [];
        _respawned.Clear();
        RegrowthConditions conditions = new(_tables.PropRegrowth, _tickRate, _isBlocked, _isWatched);
        _chunkWorld.PropEdits.Regrowth.Pass(ticks, currentTick: _clock.CurrentTick, in conditions, _respawned, waited);
        this.TellRespawned();

        // What is left to wait is saved with the chunk.
        for (int i = 0; i < waited.Count; i++)
        {
            _markTileDirty(waited[i].ChunkX * Chunk2D.Size, waited[i].ChunkY * Chunk2D.Size);
        }
    }

    private void TellRespawned()
    {
        for (int i = 0; i < _respawned.Count; i++)
        {
            (int tileX, int tileY, _, float durability, TreeGrowthStage stage) = _respawned[i];
            _notice.Changed(tileX, tileY, durability, isDestroyed: false, stage);
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Props;

/// <summary>Trees and props that grow back (ADR-040): once a second, what is due comes back. Call under the world lock.</summary>
internal sealed class PropRegrowth
{
    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldTables _tables;
    private readonly IWorldClock _clock;
    private readonly ushort _tickRate;
    private readonly PropChangeNotice _notice;
    private readonly Func<int, int, bool> _isBlocked;
    private readonly Func<int, int, bool> _isWatched;
    private readonly List<(int TileX, int TileY, uint Revision, float Durability, TreeGrowthStage Stage)> _respawned = new(16);

    public PropRegrowth(
        ChunkWorld2D chunkWorld, WorldTables tables, IWorldClock clock, ushort tickRate, TilePresence presence, PropChangeNotice notice)
    {
        ArgumentNullException.ThrowIfNull(presence);
        _chunkWorld = chunkWorld;
        _tables = tables;
        _clock = clock;
        _tickRate = tickRate;
        _notice = notice;
        _isBlocked = presence.IsStoodOn;

        // ADR-040 D6: a tree within trees.deferWithinTiles of a player grows its next stage later, out of their sight.
        _isWatched = (tileX, tileY) => presence.IsNear(tileX, tileY, tables.PropRegrowth.Trees.DeferWithinTiles);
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

        for (int i = 0; i < _respawned.Count; i++)
        {
            (int tileX, int tileY, _, float durability, TreeGrowthStage stage) = _respawned[i];
            _notice.Changed(tileX, tileY, durability, isDestroyed: false, stage);
        }
    }
}

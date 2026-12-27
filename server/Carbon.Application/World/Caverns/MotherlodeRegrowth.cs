// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Props;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// A broken motherlode is back after its hours by the real clock, also when the server was down through them, and only
/// while nobody is near enough to see it (ADR-194 D10). Call under the world lock.
/// </summary>
internal sealed class MotherlodeRegrowth
{
    private const float DefaultHours = 20f;

    private readonly ChunkWorld2D _chunkWorld;
    private readonly WorldTables _tables;
    private readonly TimeProvider _time;
    private readonly PropChangeNotice _notice;
    private readonly Func<int, int, bool> _isBlocked;
    private readonly Func<int, int, int, bool> _isWatched;
    private readonly List<(int TileX, int TileY, float Durability)> _restored = [];

    public MotherlodeRegrowth(
        ChunkWorld2D chunkWorld, WorldTables tables, TimeProvider time, TilePresence presence, PropChangeNotice notice)
    {
        ArgumentNullException.ThrowIfNull(presence);
        _chunkWorld = chunkWorld;
        _tables = tables;
        _time = time;
        _notice = notice;
        _isBlocked = presence.IsStoodOn;
        _isWatched = presence.IsNear;
    }

    /// <summary>Has the lode broken on a tile come back after its hours.</summary>
    public void Schedule(int tileX, int tileY)
    {
        float hours = _tables.Treasure?.Settings.Motherlode.RegrowHours ?? DefaultHours;
        _chunkWorld.PropEdits.Restoring.Schedule(tileX, tileY, _time.GetUtcNow().ToUnixTimeMilliseconds() + (long)(hours * 3_600_000d));
        _notice.MarkDirty(tileX, tileY);
    }

    /// <summary>Brings back the lodes that are due and stages them for those who see them.</summary>
    public void StepLocked()
    {
        _restored.Clear();
        _ = _chunkWorld.PropEdits.Restoring.ProcessDue(
            _time.GetUtcNow().ToUnixTimeMilliseconds(), _tables.PropRegrowth.WatchedWithinTiles(TreeGrowthStage.Mature), _isBlocked, _isWatched, _restored);
        for (int i = 0; i < _restored.Count; i++)
        {
            (int tileX, int tileY, float durability) = _restored[i];
            _notice.Changed(tileX, tileY, durability, isDestroyed: false, TreeGrowthStage.Mature);
        }
    }
}

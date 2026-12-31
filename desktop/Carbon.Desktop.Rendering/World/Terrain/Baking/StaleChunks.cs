// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Desktop.Rendering.World.Terrain.Baking;

/// <summary>The chunks whose mesh shows a world that has changed, and since when.</summary>
internal sealed class StaleChunks
{
    private readonly Dictionary<long, StaleMark> _marks = new();

    /// <summary>
    /// Marks a chunk as out of date at the timestamp <paramref name="now"/>. A second change keeps the first time, and a
    /// chunk whose own tile changed stays that.
    /// </summary>
    public void Mark(long key, bool ownTile, long now) =>
        _marks[key] = _marks.TryGetValue(key, out StaleMark mark)
            ? mark with { OwnTile = mark.OwnTile || ownTile }
            : new StaleMark(ownTile, now);

    /// <summary>Gets the mark of a chunk that is out of date.</summary>
    public bool TryGet(long key, out StaleMark mark) => _marks.TryGetValue(key, out mark);

    /// <summary>Forgets a chunk: baked again, or its mesh is gone.</summary>
    public void Forget(long key) => _ = _marks.Remove(key);

    /// <summary>Forgets every chunk.</summary>
    public void Clear() => _marks.Clear();
}

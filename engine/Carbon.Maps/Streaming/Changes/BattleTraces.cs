// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Building.Defence;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>What battles left in a chunk: broken structures and the marks of the guard posts. It stays on the server.</summary>
public sealed class BattleTraces
{
    private readonly Dictionary<int, DefenceRuin> _ruins = new();
    private readonly Dictionary<(int Index, ulong OwnerId), DefenceMark> _marks = new();

    internal BattleTraces()
    {
    }

    internal bool IsEmpty => _ruins.Count == 0 && _marks.Count == 0;

    internal Entries<int, DefenceRuin> RuinEntries => new(_ruins);

    internal Entries<(int Index, ulong OwnerId), DefenceMark> MarkEntries => new(_marks);

    /// <summary>
    /// Gets the structures broken in a running battle, keyed by the local index of their anchor (ADR-096). Server-side
    /// state like <see cref="ChunkContents.Furnaces"/>: persisted, never replicated, and changing it does not bump <see cref="ChunkDelta.Revision"/>.
    /// </summary>
    public IReadOnlyDictionary<int, DefenceRuin> Ruins => _ruins;

    /// <summary>
    /// Gets the battle marks of guard post tiles, keyed by local tile index and plot owner (ADR-096), so another owner's
    /// battle on the same tile keeps an earlier cooldown.
    /// </summary>
    public IReadOnlyDictionary<(int Index, ulong OwnerId), DefenceMark> DefenceMarks => _marks;

    /// <summary>Records a broken structure on its anchor tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="ruin">The structure.</param>
    public void SetRuin(int localX, int localY, DefenceRuin ruin) => _ruins[ChunkDelta.ToLocalIndex(localX, localY)] = ruin;

    /// <summary>Forgets the broken structure anchored on a tile (it was built again).</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <returns><see langword="true"/> when there was one.</returns>
    public bool RemoveRuin(int localX, int localY) => _ruins.Remove(ChunkDelta.ToLocalIndex(localX, localY));

    /// <summary>Records the battle mark of a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="mark">The mark.</param>
    public void SetDefenceMark(int localX, int localY, in DefenceMark mark) =>
        _marks[(ChunkDelta.ToLocalIndex(localX, localY), mark.OwnerId)] = mark;

    internal void RestoreRuin(int index, DefenceRuin ruin) => _ruins[index] = ruin;

    internal void RestoreMark(int index, in DefenceMark mark) => _marks[(index, mark.OwnerId)] = mark;
}

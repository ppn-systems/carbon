// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>
/// What the things standing in a chunk hold: furnaces, chests and the names of structures. It stays on the server.
/// </summary>
public sealed class ChunkContents
{
    /// <summary>Longest name a structure can hold (ADR-126 D8).</summary>
    public const int MaxStructureNameLength = 24;

    private readonly Dictionary<int, FurnaceState> _furnaces = new();
    private readonly Dictionary<int, ChestState> _chests = new();
    private readonly Dictionary<int, string> _names = new();

    internal ChunkContents()
    {
    }

    internal bool IsEmpty => _furnaces.Count == 0 && _chests.Count == 0;

    internal Entries<int, FurnaceState> FurnaceEntries => new(_furnaces);

    internal Entries<int, ChestState> ChestEntries => new(_chests);

    internal Entries<int, string> NameEntries => new(_names);

    /// <summary>
    /// Gets the contents of the furnaces standing in this chunk (ADR-053), keyed by local tile index. Server-side state:
    /// it is persisted with the delta but never replicated in chunk packets, and changing it does not bump
    /// <see cref="ChunkDelta.Revision"/>.
    /// </summary>
    public IReadOnlyDictionary<int, FurnaceState> Furnaces => _furnaces;

    /// <summary>Gets the furnace contents on a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The contents, when the tile holds any.</param>
    /// <returns><see langword="true"/> when the furnace on the tile holds anything.</returns>
    public bool TryGetFurnace(int localX, int localY, out FurnaceState state) => _furnaces.TryGetValue(ChunkDelta.ToLocalIndex(localX, localY), out state);

    /// <summary>Stores the furnace contents on a tile; an empty furnace is dropped. Does not bump <see cref="ChunkDelta.Revision"/>.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The contents.</param>
    public void SetFurnace(int localX, int localY, in FurnaceState state)
    {
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        if (state.IsEmpty)
        {
            _ = _furnaces.Remove(key);
        }
        else
        {
            _furnaces[key] = state;
        }
    }

    /// <summary>
    /// Gets the contents of storage chests standing in this chunk (ADR-072), keyed by local tile index. Server-side
    /// state: persisted with the delta, never replicated in chunk packets, and changing it does not bump <see cref="ChunkDelta.Revision"/>.
    /// </summary>
    public IReadOnlyDictionary<int, ChestState> Chests => _chests;

    /// <summary>Gets the chest contents on a tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The contents, when the tile holds any.</param>
    /// <returns><see langword="true"/> when the tile holds a chest record, which is empty when it was looted.</returns>
    public bool TryGetChest(int localX, int localY, [NotNullWhen(true)] out ChestState? state) =>
        _chests.TryGetValue(ChunkDelta.ToLocalIndex(localX, localY), out state);

    /// <summary>
    /// Stores the chest contents on a tile; a null chest, or an empty one that was never filled, is dropped. Does not
    /// bump <see cref="ChunkDelta.Revision"/>.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="state">The chest contents.</param>
    public void SetChest(int localX, int localY, ChestState? state)
    {
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        if (state is null || state.IsBlank)
        {
            _ = _chests.Remove(key);
        }
        else
        {
            _chests[key] = state.Clone();
        }
    }

    /// <summary>Gets the player-given name of the structure on a tile (ADR-126 D8), or an empty string.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    public string StructureNameAt(int localX, int localY) =>
        _names.TryGetValue(ChunkDelta.ToLocalIndex(localX, localY), out string? name) ? name : string.Empty;

    /// <summary>
    /// Names the structure on a tile; an empty name clears it. Server-side state: persisted with the delta, never
    /// replicated, and changing it does not bump <see cref="ChunkDelta.Revision"/>.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="name">ASCII text of at most <see cref="MaxStructureNameLength"/> characters.</param>
    public void SetStructureName(int localX, int localY, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(name.Length, MaxStructureNameLength);
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        if (name.Length == 0)
        {
            _ = _names.Remove(key);
        }
        else
        {
            _names[key] = name;
        }
    }

    internal void ForgetName(int index) => _ = _names.Remove(index);

    internal void RestoreFurnace(int index, in FurnaceState state) => _furnaces[index] = state;

    internal void RestoreChest(int index, ChestState state) => _chests[index] = state;

    internal void RestoreName(int index, string name) => _names[index] = name;
}

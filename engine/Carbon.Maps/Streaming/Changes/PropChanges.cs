// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Props.Growth;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>What happened to the props of a chunk: states, respawn ticks, growth and planted trees. It is sent.</summary>
public sealed class PropChanges
{
    private readonly ChunkRevision _revision;
    private readonly Dictionary<int, PropDestructibility> _propStates = new();
    private readonly Dictionary<int, ulong> _propRespawnTicks = new();
    private readonly Dictionary<int, TreeGrowth> _propStages = new();
    private readonly Dictionary<int, MapPropKind> _planted = new();
    private readonly ReadOnlyDictionary<int, PropDestructibility> _propStatesView;
    private readonly ReadOnlyDictionary<int, MapPropKind> _plantedView;
    private DueTimes? _due;
    private int _slot;

    internal PropChanges(ChunkRevision revision)
    {
        _revision = revision;
        _propStatesView = _propStates.AsReadOnly();
        _plantedView = _planted.AsReadOnly();
        this.Restores = new PropRestores(revision);
    }

    /// <summary>Gets the broken props that wait for a time of the real clock. Stored, not sent.</summary>
    public PropRestores Restores { get; }

    internal bool IsEmpty => _propStates.Count == 0 && _planted.Count == 0;

    internal Entries<int, PropDestructibility> StateEntries => new(_propStates);

    internal Entries<int, MapPropKind> PlantedEntries => new(_planted);

    /// <summary>Gets the overridden prop states, keyed by the local index of the tile the prop is anchored on.</summary>
    public ReadOnlyDictionary<int, PropDestructibility> PropStates => _propStatesView;

    /// <summary>
    /// Gets the trees players planted on tiles that had no prop (ADR-040 D1), keyed by local tile index. They are added to
    /// the chunk when it is built; their growth is an ordinary prop state.
    /// </summary>
    public ReadOnlyDictionary<int, MapPropKind> PlantedProps => _plantedView;

    /// <summary>Records a tree a player planted on a tile that had no prop.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="type">The tree type it grows into.</param>
    public void SetPlanted(int localX, int localY, MapPropKind type)
    {
        _planted[ChunkDelta.ToLocalIndex(localX, localY)] = type;
        _revision.Raise();
    }

    /// <summary>
    /// Records a prop state override with its tree growth stage (ADR-040 D1) and an optional tick: for a destroyed prop,
    /// when it comes back; for a growing tree (any stage but mature), when it grows into the next stage.
    /// </summary>
    /// <param name="localX">Local tile X of the prop anchor.</param>
    /// <param name="localY">Local tile Y of the prop anchor.</param>
    /// <param name="state">The new prop state.</param>
    /// <param name="respawnAtTick">The tick it comes back or grows (0 = never).</param>
    /// <param name="growth">The tree growth stage and type (<c>default</c>, mature, for every other prop).</param>
    public void SetPropState(int localX, int localY, PropDestructibility state, ulong respawnAtTick, TreeGrowth growth)
    {
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        _propStates[key] = state;
        if (growth.Stage == TreeGrowthStage.Mature)
        {
            _ = _propStages.Remove(key);
        }
        else
        {
            _propStages[key] = growth;
        }

        if ((state.IsDestroyed || growth.Stage != TreeGrowthStage.Mature) && respawnAtTick > 0)
        {
            this.WaitUntil(key, respawnAtTick);
        }
        else
        {
            _ = _propRespawnTicks.Remove(key);
        }

        _revision.Raise();
    }

    /// <summary>Gets the tree growth recorded for the prop on a local tile index (<c>default</c>, mature, when none is).</summary>
    /// <param name="key">Local tile index.</param>
    /// <returns>The stage and tree type.</returns>
    public TreeGrowth GrowthAt(int key) => _propStages.TryGetValue(key, out TreeGrowth growth) ? growth : default;

    /// <summary>Gets the tree growth stage recorded for the prop on a local tile index (mature when none is).</summary>
    /// <param name="key">Local tile index.</param>
    /// <returns>The stage.</returns>
    public TreeGrowthStage GrowthStageAt(int key) => this.GrowthAt(key).Stage;

    /// <summary>Gets the number of destroyed props waiting for a scheduled respawn.</summary>
    public int PendingRespawnCount => _propRespawnTicks.Count;

    /// <summary>Gets the world tick a destroyed prop on the tile comes back at.</summary>
    /// <param name="localX">Local tile X of the prop anchor.</param>
    /// <param name="localY">Local tile Y of the prop anchor.</param>
    /// <param name="respawnAtTick">The scheduled tick.</param>
    /// <returns><see langword="true"/> when a respawn is scheduled (otherwise a destroyed prop is permanent).</returns>
    public bool TryGetRespawnTick(int localX, int localY, out ulong respawnAtTick) =>
        _propRespawnTicks.TryGetValue(ChunkDelta.ToLocalIndex(localX, localY), out respawnAtTick);

    /// <summary>
    /// Adds the local tile index of every destroyed prop whose scheduled respawn tick has arrived to <paramref name="due"/>.
    /// Changes nothing; complete each with <see cref="CompleteRespawn"/> or push it back with <see cref="DeferRespawn"/>.
    /// </summary>
    /// <param name="currentTick">Current world simulation tick.</param>
    /// <param name="due">Destination, not cleared.</param>
    /// <returns>The number of indices added.</returns>
    internal int CollectDueRespawns(ulong currentTick, List<int> due)
    {
        int added = 0;
        foreach (KeyValuePair<int, ulong> kvp in _propRespawnTicks)
        {
            if (kvp.Value <= currentTick)
            {
                due.Add(kvp.Key);
                added++;
            }
        }

        return added;
    }

    /// <summary>Drops the destroyed state of the prop on a local tile index, so the baseline prop stands again.</summary>
    /// <param name="key">Local tile index.</param>
    /// <returns><see langword="true"/> when a prop state was removed.</returns>
    internal bool CompleteRespawn(int key)
    {
        _ = _propRespawnTicks.Remove(key);
        _ = _propStages.Remove(key);
        this.Restores.Forget(key);
        if (!_propStates.Remove(key))
        {
            return false;
        }

        _revision.Raise();
        return true;
    }

    /// <summary>Moves a scheduled respawn to a later tick (the tile is blocked now). Does not change the revision.</summary>
    /// <param name="key">Local tile index.</param>
    /// <param name="respawnAtTick">The new tick.</param>
    internal void DeferRespawn(int key, ulong respawnAtTick)
    {
        if (_propRespawnTicks.ContainsKey(key))
        {
            this.WaitUntil(key, respawnAtTick);
        }
    }

    /// <summary>Gets the pending ticks, to walk them while they change; adds the local tile index of each to <paramref name="keys"/>.</summary>
    internal void CollectPending(List<int> keys)
    {
        foreach (int key in _propRespawnTicks.Keys)
        {
            keys.Add(key);
        }
    }

    /// <summary>Brings every pending tick <paramref name="ticks"/> closer, none before <paramref name="earliest"/>.</summary>
    internal void BringCloser(ulong ticks, ulong earliest, List<int> keys)
    {
        keys.Clear();
        this.CollectPending(keys);
        for (int i = 0; i < keys.Count; i++)
        {
            ulong at = _propRespawnTicks[keys[i]];
            this.WaitUntil(keys[i], at > earliest + ticks ? at - ticks : earliest);
        }
    }

    /// <summary>Says from now on in <paramref name="respawns"/> and <paramref name="restores"/> when props are due here.</summary>
    /// <param name="slot">The place of this chunk in both.</param>
    /// <param name="respawns">The world ticks of <see cref="CollectDueRespawns"/>.</param>
    /// <param name="restores">The real times of <see cref="Restores"/>.</param>
    internal void ReportTo(int slot, DueTimes respawns, DueTimes restores)
    {
        _slot = slot;
        _due = respawns;
        this.ReportEarliest();
        this.Restores.ReportTo(slot, restores);
    }

    /// <summary>Reports the first respawn tick anew, once the due ones are dealt with.</summary>
    internal void ReportEarliest()
    {
        ulong earliest = DueTimes.Never;
        foreach (KeyValuePair<int, ulong> kvp in _propRespawnTicks)
        {
            earliest = Math.Min(earliest, kvp.Value);
        }

        _due?.Set(_slot, earliest);
    }

    private void WaitUntil(int key, ulong tick)
    {
        _propRespawnTicks[key] = tick;
        _due?.Expect(_slot, tick);
    }

    internal bool TryGetRespawnTickByIndex(int key, out ulong respawnAtTick) =>
        _propRespawnTicks.TryGetValue(key, out respawnAtTick);

    // A stored state comes back as it was written, and raises nothing: the stored revision follows.
    internal void Restore(int index, PropDestructibility state, TreeGrowth growth, ulong respawnAtTick)
    {
        _propStates[index] = state;
        if (growth.Stage != TreeGrowthStage.Mature)
        {
            _propStages[index] = growth;
        }

        if (respawnAtTick > 0UL && (state.IsDestroyed || growth.Stage != TreeGrowthStage.Mature))
        {
            this.WaitUntil(index, respawnAtTick);
        }
    }

    internal void RestorePlanted(int index, MapPropKind type) => _planted[index] = type;

    internal void ApplyTo(Chunk2D chunk, float tileSize)
    {
        // Planted trees first, so their prop states (growth stage) below find them.
        foreach (KeyValuePair<int, MapPropKind> kvp in _planted)
        {
            int lx = kvp.Key & Chunk2D.SizeMask;
            int ly = kvp.Key >> Chunk2D.SizeBits;
            if (chunk.Props.FindIndexAt(lx, ly) < 0)
            {
                chunk.Props.Add(BiomePropTables.CreatePlantedTree(
                    kvp.Value, lx, ly, (chunk.ChunkX * Chunk2D.Size) + lx, (chunk.ChunkY * Chunk2D.Size) + ly, tileSize));
            }
        }

        foreach (KeyValuePair<int, PropDestructibility> kvp in _propStates)
        {
            int index = chunk.Props.FindIndexAt(kvp.Key & Chunk2D.SizeMask, kvp.Key >> Chunk2D.SizeBits);
            if (index >= 0)
            {
                MapProp prop = chunk.Props[index];
                TreeGrowthStage stage = this.GrowthStageAt(kvp.Key);
                chunk.Props.Set(index, kvp.Value.IsRemainderOnly
                    ? prop.WithRemaining(kvp.Value.CurrentDurability, kvp.Value.IsDestroyed, stage)
                    : prop with { Destructibility = kvp.Value, GrowthStage = stage });
            }
        }
    }
}

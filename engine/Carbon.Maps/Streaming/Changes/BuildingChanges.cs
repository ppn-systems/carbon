// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

using Carbon.Maps.Streaming.PropEditing;

namespace Carbon.Maps.Streaming.Changes;

/// <summary>What players built in a chunk: structures, sites, ownership records tiles without a roof and fallen banners. It is sent.</summary>
public sealed class BuildingChanges
{
    private readonly ChunkRevision _revision;
    private readonly ChunkContents _contents;
    private readonly Dictionary<int, StructureTile> _structures = new();
    private readonly Dictionary<int, ConstructionSite> _sites = new();
    private readonly Dictionary<int, StructureRecord> _records = new();
    private readonly HashSet<int> _noRoof = new();
    private readonly HashSet<int> _fallen = new();
    private readonly ReadOnlyDictionary<int, StructureTile> _structuresView;
    private readonly ReadOnlyDictionary<int, ConstructionSite> _sitesView;
    private readonly ReadOnlyDictionary<int, StructureRecord> _recordsView;
    private readonly ReadOnlySet<int> _noRoofView;
    private HashSet<int>? _leftOutStructures;

    // The contents hold the name of a structure, which goes with its record.
    internal BuildingChanges(ChunkRevision revision, ChunkContents contents)
    {
        _revision = revision;
        _contents = contents;
        _structuresView = _structures.AsReadOnly();
        _sitesView = _sites.AsReadOnly();
        _recordsView = _records.AsReadOnly();
        _noRoofView = new(_noRoof);
    }

    internal bool IsEmpty => _structures.Count == 0 && _sites.Count == 0 && _records.Count == 0 && _noRoof.Count == 0 && _fallen.Count == 0;

    internal Entries<int, StructureTile> StructureEntries => new(_structures);

    internal Entries<int, ConstructionSite> SiteEntries => new(_sites);

    internal Entries<int, StructureRecord> RecordEntries => new(_records);

    internal SetEntries<int> NoRoofEntries => new(_noRoof);

    internal SetEntries<int> FallenEntries => new(_fallen);

    /// <summary>Gets the constructed structures in this chunk, keyed by local tile index (<c>localY * Chunk2D.Size + localX</c>).</summary>
    public ReadOnlyDictionary<int, StructureTile> Structures => _structuresView;

    /// <summary>
    /// Gets the construction sites (blueprints / frames) anchored in this chunk, keyed by the local index of the anchor tile.
    /// Treat the values as read-only snapshots.
    /// </summary>
    public ReadOnlyDictionary<int, ConstructionSite> Sites => _sitesView;

    /// <summary>Gets the ownership / footprint records of completed structure tiles, keyed by local tile index.</summary>
    public ReadOnlyDictionary<int, StructureRecord> StructureRecords => _recordsView;

    /// <summary>Gets the local tile indices explicitly marked as no-roof zones (ADR-046 D3).</summary>
    public ReadOnlySet<int> NoRoofTiles => _noRoofView;

    /// <summary>
    /// Gets how many structure tiles the last load left out because the catalog does not know their kind.
    /// </summary>
    public int LeftOutStructureCount => _leftOutStructures?.Count ?? 0;

    /// <summary>Marks or clears a tile as a no-roof zone within this chunk delta.</summary>
    public void SetNoRoof(int localX, int localY, bool noRoof)
    {
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        bool changed = noRoof ? _noRoof.Add(key) : _noRoof.Remove(key);
        if (changed)
        {
            _revision.Raise();
        }
    }

    /// <summary>Gets whether the banner that stood on the tile has fallen (ADR-205 D7).</summary>
    public bool HasFallen(int localX, int localY) => _fallen.Contains(ChunkDelta.ToLocalIndex(localX, localY));

    /// <summary>Marks that the banner on the tile has fallen, for good.</summary>
    public void SetFallen(int localX, int localY)
    {
        if (_fallen.Add(ChunkDelta.ToLocalIndex(localX, localY)))
        {
            _revision.Raise();
        }
    }

    /// <summary>Records or updates a constructed structure on a tile within the chunk.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="structure">The constructed structure state.</param>
    public void SetStructure(int localX, int localY, in StructureTile structure)
    {
        _structures[ChunkDelta.ToLocalIndex(localX, localY)] = structure;
        _revision.Raise();
    }

    /// <summary>Removes a constructed structure from the chunk delta (e.g. after demolition).</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    public void RemoveStructure(int localX, int localY)
    {
        _ = _structures.Remove(ChunkDelta.ToLocalIndex(localX, localY));
        _revision.Raise();
    }

    /// <summary>Records or updates a construction site anchored on a tile; the delta keeps its own snapshot copy.</summary>
    /// <param name="localX">Local tile X of the anchor.</param>
    /// <param name="localY">Local tile Y of the anchor.</param>
    /// <param name="site">The site state.</param>
    public void SetSite(int localX, int localY, ConstructionSite site)
    {
        ArgumentNullException.ThrowIfNull(site);
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        if (!_sites.TryGetValue(key, out ConstructionSite? existing) || !existing.TryCopyFrom(site))
        {
            _sites[key] = site.Clone();
        }

        _revision.Raise();
    }

    /// <summary>Removes a construction site (completed, cancelled).</summary>
    /// <param name="localX">Local tile X of the anchor.</param>
    /// <param name="localY">Local tile Y of the anchor.</param>
    public void RemoveSite(int localX, int localY)
    {
        _ = _sites.Remove(ChunkDelta.ToLocalIndex(localX, localY));
        _revision.Raise();
    }

    /// <summary>Records the ownership / footprint metadata of a completed structure tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="record">The record.</param>
    public void SetStructureRecord(int localX, int localY, StructureRecord record)
    {
        _records[ChunkDelta.ToLocalIndex(localX, localY)] = record;
        _revision.Raise();
    }

    /// <summary>Removes the ownership record of a structure tile.</summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    public void RemoveStructureRecord(int localX, int localY)
    {
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        _ = _records.Remove(key);
        _contents.ForgetName(key);
        _revision.Raise();
    }

    /// <summary>
    /// Refreshes the cached wall connectivity mask of a recorded structure when an adjacent tile changes,
    /// without bumping <see cref="ChunkDelta.Revision"/>.
    /// </summary>
    /// <param name="localX">Local tile X.</param>
    /// <param name="localY">Local tile Y.</param>
    /// <param name="connectivity">The recomputed wall connectivity mask.</param>
    internal void RefreshStructureConnectivity(int localX, int localY, WallConnectivityMask connectivity)
    {
        int key = ChunkDelta.ToLocalIndex(localX, localY);
        if (_structures.TryGetValue(key, out StructureTile existing))
        {
            _structures[key] = existing.WithConnectivity(connectivity);
        }
    }

    internal void LeaveOutStructure(int index) => (_leftOutStructures ??= []).Add(index);

    // The ownership record and the name of a tile that was left out go with it.
    internal void DropLeftOutRecords()
    {
        foreach (int index in _leftOutStructures ?? [])
        {
            _ = _records.Remove(index);
            _contents.ForgetName(index);
        }
    }

    internal void RestoreStructure(int index, in StructureTile tile) => _structures[index] = tile;

    internal void RestoreSite(int index, ConstructionSite site) => _sites[index] = site;

    internal void RestoreRecord(int index, StructureRecord record) => _records[index] = record;

    internal void RestoreNoRoof(int index) => _ = _noRoof.Add(index);

    internal void RestoreFallen(int index) => _ = _fallen.Add(index);

    // Every piece in the chunk takes what grew beneath it.
    internal void ApplyTo(Chunk2D chunk)
    {
        foreach (KeyValuePair<int, StructureTile> kvp in _structures)
        {
            if (kvp.Value.IsOccupied)
            {
                PropsBeneath.Take(chunk, kvp.Key & Chunk2D.SizeMask, kvp.Key >> Chunk2D.SizeBits);
            }
        }
    }
}

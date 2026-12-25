// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// In-memory store of construction sites (blueprints / frames) and per-tile ownership records of completed structures.
/// When owned by a <see cref="Streaming.ChunkWorld2D"/> every change is mirrored into the chunk delta so it is
/// persisted and synced like <see cref="BuildingGrid"/> structures (ADR-001). Not thread-safe: mutate under the world lock.
/// </summary>
public sealed class ConstructionLedger
{
    private readonly Dictionary<(int X, int Y), ConstructionSite> _sites = new();
    private readonly Dictionary<(int X, int Y), (int X, int Y)> _reservations = new();
    private readonly Dictionary<(int X, int Y), StructureRecord> _records = new();
    private readonly Dictionary<ulong, HashSet<(int X, int Y)>> _anchorsByOwner = new();

    // Sites anchored plus records located in each chunk, so importing a chunk with neither costs nothing.
    private readonly Dictionary<(int X, int Y), int> _entriesByChunk = new();
    private readonly Action<int, int, ConstructionSite?>? _onSiteChanged;
    private readonly Action<int, int, StructureRecord?>? _onRecordChanged;
    private readonly Action<int, int, StructureKind>? _onFloorBeneathChanged;

    /// <summary>Initializes a new standalone instance of the <see cref="ConstructionLedger"/> class.</summary>
    public ConstructionLedger()
    {
    }

    internal ConstructionLedger(
        Action<int, int, ConstructionSite?> onSiteChanged,
        Action<int, int, StructureRecord?> onRecordChanged,
        Action<int, int, StructureKind>? onFloorBeneathChanged = null)
    {
        _onFloorBeneathChanged = onFloorBeneathChanged;
        _onSiteChanged = onSiteChanged;
        _onRecordChanged = onRecordChanged;
    }

    /// <summary>Gets the number of active construction sites.</summary>
    internal int SiteCount => _sites.Count;

    /// <summary>Gets the number of tiles carrying a structure record.</summary>
    internal int RecordCount => _records.Count;

    /// <summary>Resolves the site covering a world tile.</summary>
    /// <param name="worldTileX">World tile X (any footprint tile).</param>
    /// <param name="worldTileY">World tile Y (any footprint tile).</param>
    /// <param name="anchorX">Anchor tile X of the site.</param>
    /// <param name="anchorY">Anchor tile Y of the site.</param>
    /// <param name="site">The site.</param>
    /// <returns><c>true</c> when a site covers the tile.</returns>
    public bool TryGetSiteAt(int worldTileX, int worldTileY, out int anchorX, out int anchorY, out ConstructionSite site)
    {
        if (_reservations.TryGetValue((worldTileX, worldTileY), out (int X, int Y) anchor) &&
            _sites.TryGetValue(anchor, out ConstructionSite? found))
        {
            (anchorX, anchorY) = anchor;
            site = found;
            return true;
        }

        anchorX = 0;
        anchorY = 0;
        site = null!;
        return false;
    }

    /// <summary>Evaluates whether a site reserves the tile.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <returns><c>true</c> when reserved.</returns>
    public bool IsReserved(int worldTileX, int worldTileY) => _reservations.ContainsKey((worldTileX, worldTileY));

    /// <summary>Counts the sites of an owner that nothing has been delivered to.</summary>
    /// <param name="ownerId">Owner id.</param>
    /// <returns>The number of such sites.</returns>
    public int CountUnpaidSites(ulong ownerId)
    {
        int count = 0;
        foreach (KeyValuePair<(int X, int Y), ConstructionSite> entry in _sites)
        {
            if (entry.Value.OwnerId == ownerId && !entry.Value.HasDeliveries)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Appends the anchor of every site.</summary>
    /// <param name="anchors">Receives the anchors.</param>
    public void CollectSiteAnchors(List<(int X, int Y)> anchors)
    {
        ArgumentNullException.ThrowIfNull(anchors);
        anchors.AddRange(_sites.Keys);
    }

    /// <summary>Gets the ownership record of a completed structure tile.</summary>
    /// <param name="worldTileX">World tile X.</param>
    /// <param name="worldTileY">World tile Y.</param>
    /// <param name="record">The record.</param>
    /// <returns><c>true</c> when the tile has a record.</returns>
    public bool TryGetRecord(int worldTileX, int worldTileY, out StructureRecord record) =>
        _records.TryGetValue((worldTileX, worldTileY), out record);

    /// <summary>
    /// Finds the first intact structure anchor owned by <paramref name="ownerId"/> matching <paramref name="kind"/>.
    /// Caller must hold the world lock.
    /// </summary>
    /// <param name="ownerId">Owner player or faction identifier.</param>
    /// <param name="buildings">Building grid used to verify the structure is still occupied and intact.</param>
    /// <param name="kind">Target structure kind.</param>
    /// <param name="tileX">Resolved anchor world tile X.</param>
    /// <param name="tileY">Resolved anchor world tile Y.</param>
    /// <returns><see langword="true"/> when a matching intact structure anchor was found.</returns>
    public bool TryFindFirstOwnedAnchor(ulong ownerId, BuildingGrid buildings, StructureKind kind, out int tileX, out int tileY)
    {
        ArgumentNullException.ThrowIfNull(buildings);

        if (_anchorsByOwner.TryGetValue(ownerId, out HashSet<(int X, int Y)>? anchors))
        {
            foreach ((int x, int y) in anchors)
            {
                if (buildings.TryGetStructure(x, y, out StructureTile st) && st.IsOccupied && !st.IsDestroyed && st.Type == kind)
                {
                    tileX = x;
                    tileY = y;
                    return true;
                }
            }
        }

        tileX = 0;
        tileY = 0;
        return false;
    }

    /// <summary>
    /// Appends all intact structure anchors owned by <paramref name="ownerId"/> matching <paramref name="kind"/> to <paramref name="results"/>.
    /// Caller must hold the world lock.
    /// </summary>
    /// <param name="ownerId">Owner player or faction identifier.</param>
    /// <param name="buildings">Building grid used to verify each structure is still occupied and intact.</param>
    /// <param name="kind">Target structure kind.</param>
    /// <param name="results">Destination list receiving matching anchor coordinates.</param>
    public void CollectOwnedAnchors(ulong ownerId, BuildingGrid buildings, StructureKind kind, List<(int TileX, int TileY)> results)
    {
        ArgumentNullException.ThrowIfNull(buildings);
        ArgumentNullException.ThrowIfNull(results);

        if (!_anchorsByOwner.TryGetValue(ownerId, out HashSet<(int X, int Y)>? anchors))
        {
            return;
        }

        foreach ((int x, int y) in anchors)
        {
            if (buildings.TryGetStructure(x, y, out StructureTile st) && st.IsOccupied && !st.IsDestroyed && st.Type == kind)
            {
                results.Add((x, y));
            }
        }
    }

    /// <summary>
    /// Applies a site pushed by the server (client side) without firing persistence callbacks, replacing any site
    /// anchored at the same tile. Delivered quantities are not tracked on clients.
    /// </summary>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    /// <param name="type">Structure type being built.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <param name="width">Rotated footprint width.</param>
    /// <param name="height">Rotated footprint height.</param>
    /// <param name="stage">Site stage (<see cref="ConstructionStage.Blueprint"/> or <see cref="ConstructionStage.Frame"/>).</param>
    /// <param name="workDone">Accumulated work points.</param>
    public void ImportSite(int anchorX, int anchorY, StructureKind type, StructureRotation rotation, int width, int height, ConstructionStage stage, float workDone)
    {
        if (stage is not (ConstructionStage.Blueprint or ConstructionStage.Frame))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "Only blueprints and frames are construction sites.");
        }

        _ = this.RemoveSiteSilently(anchorX, anchorY);
        ConstructionSite site = new(type, rotation, ownerId: 0, width, height)
        {
            Stage = stage,
            WorkDone = workDone
        };
        this.PutSite(anchorX, anchorY, site);
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                _reservations[(anchorX + dx, anchorY + dy)] = (anchorX, anchorY);
            }
        }
    }

    /// <summary>Removes a site the server reported as finished or cancelled (client side), without callbacks.</summary>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    /// <returns><c>true</c> when a site was removed.</returns>
    public bool ForgetSite(int anchorX, int anchorY) => this.RemoveSiteSilently(anchorX, anchorY);

    internal void AddSite(int anchorX, int anchorY, ConstructionSite site)
    {
        this.PutSite(anchorX, anchorY, site);
        for (int dy = 0; dy < site.Height; dy++)
        {
            for (int dx = 0; dx < site.Width; dx++)
            {
                _reservations[(anchorX + dx, anchorY + dy)] = (anchorX, anchorY);
            }
        }

        _onSiteChanged?.Invoke(anchorX, anchorY, site);
    }

    internal void NotifySiteChanged(int anchorX, int anchorY, ConstructionSite site) =>
        _onSiteChanged?.Invoke(anchorX, anchorY, site);

    internal bool RemoveSite(int anchorX, int anchorY)
    {
        if (!this.RemoveSiteSilently(anchorX, anchorY))
        {
            return false;
        }

        _onSiteChanged?.Invoke(anchorX, anchorY, null);
        return true;
    }

    internal void SetRecord(int worldTileX, int worldTileY, StructureRecord record)
    {
        this.SetRecordSilently(worldTileX, worldTileY, record);
        _onRecordChanged?.Invoke(worldTileX, worldTileY, record);
    }

    internal void RemoveRecord(int worldTileX, int worldTileY)
    {
        if (this.RemoveRecordSilently(worldTileX, worldTileY))
        {
            _onRecordChanged?.Invoke(worldTileX, worldTileY, null);
        }
    }

    /// <summary>
    /// Replaces the sites anchored in, and records located in, a chunk with imported delta state without firing callbacks.
    /// </summary>
    internal void ApplyChunk(
        int chunkX,
        int chunkY,
        IReadOnlyDictionary<int, ConstructionSite> sites,
        IReadOnlyDictionary<int, StructureRecord> records)
    {
        if (sites.Count == 0 && records.Count == 0 && !_entriesByChunk.ContainsKey((chunkX, chunkY)))
        {
            return;
        }

        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                int wx = baseX + lx;
                int wy = baseY + ly;
                int localIndex = (ly * Chunk2D.Size) + lx;

                _ = this.RemoveSiteSilently(wx, wy);
                if (sites.TryGetValue(localIndex, out ConstructionSite? site))
                {
                    ConstructionSite copy = site.Clone();
                    this.PutSite(wx, wy, copy);
                    for (int dy = 0; dy < copy.Height; dy++)
                    {
                        for (int dx = 0; dx < copy.Width; dx++)
                        {
                            _reservations[(wx + dx, wy + dy)] = (wx, wy);
                        }
                    }
                }

                if (records.TryGetValue(localIndex, out StructureRecord record))
                {
                    this.SetRecordSilently(wx, wy, record);
                }
                else
                {
                    _ = this.RemoveRecordSilently(wx, wy);
                }
            }
        }
    }

    private void PutSite(int anchorX, int anchorY, ConstructionSite site)
    {
        if (!_sites.ContainsKey((anchorX, anchorY)))
        {
            this.CountEntry(anchorX, anchorY, 1);
        }

        _sites[(anchorX, anchorY)] = site;
    }

    private void CountEntry(int worldTileX, int worldTileY, int change)
    {
        (int X, int Y) chunk = (Chunk2D.ToChunkCoord(worldTileX), Chunk2D.ToChunkCoord(worldTileY));
        int count = _entriesByChunk.GetValueOrDefault(chunk) + change;
        if (count == 0)
        {
            _ = _entriesByChunk.Remove(chunk);
        }
        else
        {
            _entriesByChunk[chunk] = count;
        }
    }

    private bool RemoveSiteSilently(int anchorX, int anchorY)
    {
        if (!_sites.Remove((anchorX, anchorY), out ConstructionSite? site))
        {
            return false;
        }

        this.CountEntry(anchorX, anchorY, -1);
        for (int dy = 0; dy < site.Height; dy++)
        {
            for (int dx = 0; dx < site.Width; dx++)
            {
                _ = _reservations.Remove((anchorX + dx, anchorY + dy));
            }
        }

        return true;
    }

    private void SetRecordSilently(int worldTileX, int worldTileY, StructureRecord record)
    {
        (int X, int Y) key = (worldTileX, worldTileY);
        if (_records.TryGetValue(key, out StructureRecord previous))
        {
            this.UntrackAnchor(key, previous);
        }
        else
        {
            this.CountEntry(worldTileX, worldTileY, 1);
        }

        _records[key] = record;
        _onFloorBeneathChanged?.Invoke(worldTileX, worldTileY, record.FloorBeneath);
        if (IsIndexedAnchor(in record))
        {
            if (!_anchorsByOwner.TryGetValue(record.OwnerId, out HashSet<(int X, int Y)>? anchors))
            {
                anchors = [];
                _anchorsByOwner[record.OwnerId] = anchors;
            }

            _ = anchors.Add(key);
        }
    }

    private bool RemoveRecordSilently(int worldTileX, int worldTileY)
    {
        (int X, int Y) key = (worldTileX, worldTileY);
        if (!_records.Remove(key, out StructureRecord previous))
        {
            return false;
        }

        this.CountEntry(worldTileX, worldTileY, -1);
        this.UntrackAnchor(key, previous);
        _onFloorBeneathChanged?.Invoke(worldTileX, worldTileY, StructureKind.None);
        return true;
    }

    private void UntrackAnchor((int X, int Y) key, in StructureRecord record)
    {
        if (!IsIndexedAnchor(in record))
        {
            return;
        }

        if (_anchorsByOwner.TryGetValue(record.OwnerId, out HashSet<(int X, int Y)>? anchors))
        {
            _ = anchors.Remove(key);
            if (anchors.Count == 0)
            {
                _ = _anchorsByOwner.Remove(record.OwnerId);
            }
        }
    }

    private static bool IsIndexedAnchor(in StructureRecord record) =>
        record.AnchorOffsetX == 0 &&
        record.AnchorOffsetY == 0 &&
        record.OwnerId != 0UL &&
        !StructureOwners.IsFaction(record.OwnerId);
}

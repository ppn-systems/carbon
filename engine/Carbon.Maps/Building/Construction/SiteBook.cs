// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;

namespace Carbon.Maps.Building.Construction;

/// <summary>
/// The construction sites (blueprints and frames) of a world by anchor tile, and the tiles each one reserves. When owned
/// by a <see cref="Streaming.ChunkWorld2D"/> every change is mirrored into the chunk delta so it is persisted and synced
/// like <see cref="BuildingGrid"/> structures (ADR-001). Not thread-safe: mutate under the world lock.
/// </summary>
public sealed class SiteBook
{
    private readonly Dictionary<(int X, int Y), ConstructionSite> _sites = new();
    private readonly Dictionary<(int X, int Y), (int X, int Y)> _reservations = new();
    private readonly ChunkTally _tally = new();
    private readonly Action<int, int, ConstructionSite?>? _onChanged;

    /// <summary>Initializes a book nothing outside follows.</summary>
    public SiteBook()
    {
    }

    internal SiteBook(Action<int, int, ConstructionSite?> onChanged) => _onChanged = onChanged;

    /// <summary>Gets the number of active construction sites.</summary>
    internal int Count => _sites.Count;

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

    /// <summary>
    /// Applies a site pushed by the server (client side) without firing persistence callbacks, replacing any site
    /// anchored at the same tile. Delivered quantities are not tracked on clients.
    /// </summary>
    /// <param name="type">Structure type being built.</param>
    /// <param name="rotation">Placement rotation.</param>
    /// <param name="footprint">The tiles it takes, rotated.</param>
    /// <param name="stage">Site stage (<see cref="ConstructionStage.Blueprint"/> or <see cref="ConstructionStage.Frame"/>).</param>
    /// <param name="workDone">Accumulated work points.</param>
    public void ImportSite(StructureKind type, StructureRotation rotation, Footprint footprint, ConstructionStage stage, float workDone)
    {
        if (stage is not (ConstructionStage.Blueprint or ConstructionStage.Frame))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "Only blueprints and frames are construction sites.");
        }

        _ = this.ForgetSite(footprint.AnchorX, footprint.AnchorY);
        this.Put(footprint.AnchorX, footprint.AnchorY, new ConstructionSite(type, rotation, ownerId: 0, footprint)
        {
            Stage = stage,
            WorkDone = workDone
        });
    }

    /// <summary>Removes a site the server reported as finished or cancelled (client side), without callbacks.</summary>
    /// <param name="anchorX">Anchor world tile X.</param>
    /// <param name="anchorY">Anchor world tile Y.</param>
    /// <returns><c>true</c> when a site was removed.</returns>
    public bool ForgetSite(int anchorX, int anchorY)
    {
        if (!_sites.Remove((anchorX, anchorY), out ConstructionSite? site))
        {
            return false;
        }

        _tally.Count(anchorX, anchorY, -1);
        foreach ((int x, int y) in site.Footprint)
        {
            _ = _reservations.Remove((x, y));
        }

        return true;
    }

    internal void AddSite(ConstructionSite site)
    {
        this.Put(site.Footprint.AnchorX, site.Footprint.AnchorY, site);
        _onChanged?.Invoke(site.Footprint.AnchorX, site.Footprint.AnchorY, site);
    }

    internal void NotifySiteChanged(int anchorX, int anchorY, ConstructionSite site) =>
        _onChanged?.Invoke(anchorX, anchorY, site);

    internal bool RemoveSite(int anchorX, int anchorY)
    {
        if (!this.ForgetSite(anchorX, anchorY))
        {
            return false;
        }

        _onChanged?.Invoke(anchorX, anchorY, null);
        return true;
    }

    // Replaces the sites anchored in a chunk with those of a delta, telling nobody.
    internal void ApplyChunk(int chunkX, int chunkY, IReadOnlyDictionary<int, ConstructionSite> sites)
    {
        if (sites.Count == 0 && !_tally.Holds(chunkX, chunkY))
        {
            return;
        }

        int baseX = chunkX * Chunk2D.Size;
        int baseY = chunkY * Chunk2D.Size;
        for (int ly = 0; ly < Chunk2D.Size; ly++)
        {
            for (int lx = 0; lx < Chunk2D.Size; lx++)
            {
                _ = this.ForgetSite(baseX + lx, baseY + ly);
                if (sites.TryGetValue((ly * Chunk2D.Size) + lx, out ConstructionSite? site))
                {
                    this.Put(baseX + lx, baseY + ly, site.Clone());
                }
            }
        }
    }

    // Stands a site on its anchor and reserves its tiles.
    private void Put(int anchorX, int anchorY, ConstructionSite site)
    {
        (int X, int Y) anchor = (anchorX, anchorY);
        if (!_sites.ContainsKey(anchor))
        {
            _tally.Count(anchor.X, anchor.Y, 1);
        }

        _sites[anchor] = site;
        foreach ((int x, int y) in site.Footprint)
        {
            _reservations[(x, y)] = anchor;
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// Client-side construction view: the site and deconstruction markers the server pushes, and placement previews run
/// with the same <see cref="PlacementRule"/> the server uses. Every member runs under the session's world
/// lock (the <c>Locked</c> suffix); nothing here mutates authoritative state.
/// </summary>
internal sealed class ConstructionSession
{
    private readonly ConstructionMarkerBook _markers = new();
    private readonly BuildPermissionTable _previewPermissions = new();
    private PlacementRule? _previewRule;
    private ChunkWorld2D? _previewWorld;
    private StructureCatalog? _previewCatalog;
    private IReadOnlyList<RemoteEntityView> _previewRemotes = [];
    private float _previewTileSize = 32f;
    private int _previewLocalTileX = int.MinValue;
    private int _previewLocalTileY = int.MinValue;
    private long _ringCentre = long.MinValue;

    /// <summary>Forgets every marker (world entry or disconnect).</summary>
    public void ClearLocked()
    {
        _markers.Clear();
        _ringCentre = long.MinValue;
    }

    /// <summary>The hero rejoined: no deconstruction is known to run still.</summary>
    public void ForgetDeconstructionsLocked()
    {
        _markers.ForgetDeconstructions();
        _ringCentre = long.MinValue;
    }

    /// <summary>
    /// The hero stands in a chunk: a deconstruction that left the ring of chunks around it is no longer heard of. A site
    /// stays, because an unchanged chunk is not sent again.
    /// </summary>
    public void FollowLocked(int chunkX, int chunkY)
    {
        long centre = Chunk2D.PackKey(chunkX, chunkY);
        if (centre != _ringCentre)
        {
            _ringCentre = centre;
            _markers.ForgetDeconstructionsBeyond(chunkX, chunkY, ChunkDeltaRequests.Radius);
        }
    }

    /// <summary>Copies the current markers into <paramref name="destination"/>.</summary>
    public void CopyMarkersLocked(List<ConstructionMarker> destination) => _markers.CopyTo(destination);

    /// <summary>
    /// Validates a placement against <paramref name="world"/>, treating the local player's tile and every remote
    /// entity's tile (except loot and projectiles) as occupied.
    /// </summary>
    public BuildOutcomeCode PreviewLocked(
        ChunkWorld2D world,
        StructureCatalog catalog,
        IReadOnlyList<RemoteEntityView> remotes,
        Vector2 localPosition,
        float tileSize,
        int tileX,
        int tileY,
        StructureKind type,
        StructureRotation rotation)
    {
        if (!ReferenceEquals(_previewWorld, world) || !ReferenceEquals(_previewCatalog, catalog) || _previewRule is null)
        {
            _previewWorld = world;
            _previewCatalog = catalog;
            _previewRule = PlacementRule.ForWorld(world, catalog, _previewPermissions, this.IsEntityOnTile);
        }

        _previewRemotes = remotes;
        _previewTileSize = tileSize;
        _previewLocalTileX = (int)MathF.Floor(localPosition.X / tileSize);
        _previewLocalTileY = (int)MathF.Floor(localPosition.Y / tileSize);
        return _previewRule.Validate(tileX, tileY, type, rotation);
    }

    /// <summary>
    /// Applies a pushed marker and keeps the client's construction ledger in step, so placement previews see fresh
    /// sites before the next chunk refetch.
    /// </summary>
    public void ApplyMarkerLocked(in ConstructionMarker marker, ChunkWorld2D? world, StructureCatalog? catalog)
    {
        _markers.Apply(in marker);
        if (world is null || marker.IsDeconstruction)
        {
            return;
        }

        if (marker.Stage is ConstructionStage.Blueprint or ConstructionStage.Frame)
        {
            float work = catalog is not null && catalog.TryGet(marker.Type, out StructureDefinition definition) ? definition.WorkAmount : 0f;
            world.Construction.ImportSite(marker.Type, marker.Rotation, new Footprint(marker.AnchorX, marker.AnchorY, marker.Width, marker.Height), marker.Stage, marker.Progress * work);
        }
        else
        {
            _ = world.Construction.ForgetSite(marker.AnchorX, marker.AnchorY);
        }
    }

    /// <summary>Refreshes site markers from a chunk delta just imported.</summary>
    public void OnChunkDeltaImportedLocked(ChunkDelta delta, StructureCatalog? catalog)
    {
        if (catalog is not null)
        {
            _markers.ReplaceChunkSites(delta.ChunkX, delta.ChunkY, delta.Buildings.Sites, catalog);
        }
    }

    private bool IsEntityOnTile(int tileX, int tileY)
    {
        if (tileX == _previewLocalTileX && tileY == _previewLocalTileY)
        {
            return true;
        }

        for (int i = 0; i < _previewRemotes.Count; i++)
        {
            RemoteEntityView remote = _previewRemotes[i];
            if (remote.Kind is EntityKind.LootDrop or EntityKind.Projectile or EntityKind.Pet)
            {
                continue;
            }

            if ((int)MathF.Floor(remote.Position.X / _previewTileSize) == tileX && (int)MathF.Floor(remote.Position.Y / _previewTileSize) == tileY)
            {
                return true;
            }
        }

        return false;
    }
}

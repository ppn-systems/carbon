// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.World.Chunks;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World.Building;

/// <summary>
/// Client-side construction view: the site and deconstruction markers the server pushes, and placement previews run
/// with the same <see cref="PlacementRule"/> the server uses. Members with the <c>Locked</c> suffix run under the world
/// lock, the others take it; nothing here mutates authoritative state.
/// </summary>
/// <param name="world">The replicated world.</param>
/// <param name="avatar">Where the hero stands.</param>
/// <param name="structures">The structures' definitions in use.</param>
/// <param name="remotes">Who else stands about.</param>
internal sealed class ConstructionSession(
    ReplicatedWorld world,
    LocalAvatar avatar,
    SyncedStructureCatalog structures,
    Func<IReadOnlyList<RemoteEntityView>> remotes) : SessionFeature
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly LocalAvatar _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
    private readonly SyncedStructureCatalog _structures = structures ?? throw new ArgumentNullException(nameof(structures));
    private readonly Func<IReadOnlyList<RemoteEntityView>> _remotes = remotes ?? throw new ArgumentNullException(nameof(remotes));
    private readonly ConstructionMarkerBook _markers = new();
    private readonly PlacementPreview _preview = new();
    private long _ringCentre = long.MinValue;

    /// <summary>Forgets every marker and what the preview read in the world (world entry or disconnect).</summary>
    public void ClearLocked()
    {
        _markers.Clear();
        _ringCentre = long.MinValue;
        _preview.ForgetLocked();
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
    public void CopyConstructionMarkers(List<ConstructionMarker> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            _markers.CopyTo(destination);
        }
    }

    /// <summary>Gets whether a tile lies in an open frame of a kind of piece.</summary>
    public bool HasOpenFrameLocked(int tileX, int tileY, StructureKind type) => _markers.HasSite(tileX, tileY, type);

    /// <summary>
    /// Validates a placement against the world, treating the local player's tile and every remote entity's tile (except
    /// loot and projectiles) as occupied.
    /// </summary>
    public BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height)
    {
        width = 1;
        height = 1;
        if (_structures.Current is not { } catalog || !catalog.TryGet(type, out StructureDefinition definition))
        {
            return BuildOutcomeCode.UnknownStructure;
        }

        (width, height) = definition.GetFootprint(rotation);

        // Snapshot entity positions before taking the world lock (both properties synchronize internally).
        IReadOnlyList<RemoteEntityView> others = _remotes();
        Vector2 local = _avatar.Position;

        lock (_world.Gate)
        {
            if (_world.ChunkWorld is not { } world)
            {
                return BuildOutcomeCode.NotFound;
            }

            return _preview.PreviewLocked(world, catalog, others, local, _avatar.TileSize, tileX, tileY, type, rotation);
        }
    }

    public void OnMapConstructionChangedEvent(MapConstructionChangedEvent pkt)
    {
        ConstructionMarker marker = new(
            pkt.TileX,
            pkt.TileY,
            Math.Max(1, pkt.Size & 0x0F),
            Math.Max(1, pkt.Size >> 4),
            (StructureKind)pkt.StructureType,
            (StructureRotation)(pkt.Rotation & 0x03),
            (ConstructionStage)pkt.Stage,
            Math.Clamp(pkt.Progress, 0f, 1f),
            pkt.IsDeconstruction);

        // The marker is a copy, so the mutation can run later on the main thread (audit TS-2).
        _world.Post(WorldInboxEvent.ForConstructionMarker(marker));
    }

    /// <summary>
    /// Applies a pushed marker and keeps the client's construction ledger in step, so placement previews see fresh
    /// sites before the next chunk refetch; the doors and walls beside a new or gone site are drawn again, and so is the
    /// tile a floor is being laid on under a piece.
    /// </summary>
    /// <returns>Whether a floor under a piece is done with, finished or given up: no push of the tile says which.</returns>
    public bool ApplyConstructionMarker(in ConstructionMarker marker)
    {
        lock (_world.Gate)
        {
            ChunkWorld2D? world = _world.ChunkWorld;
            bool had = world is not null && WallLikeSites.IsAnchoredAt(world, marker.AnchorX, marker.AnchorY);
            ConstructionStage under = world is null ? ConstructionStage.None : FloorSitesUnderPieces.StageAt(world, marker.AnchorX, marker.AnchorY);
            this.KeepLocked(in marker, world);
            if (world is not null &&
                (had != WallLikeSites.IsAnchoredAt(world, marker.AnchorX, marker.AnchorY) ||
                 under != FloorSitesUnderPieces.StageAt(world, marker.AnchorX, marker.AnchorY)))
            {
                _world.Changed.QueueMeshesAround(marker.AnchorX, marker.AnchorY, 1);
            }

            // A piece placed at once in creative mode never had a site: its marker names the floor.
            return !marker.IsDeconstruction && marker.Stage is ConstructionStage.Removed or ConstructionStage.Complete &&
                (under != ConstructionStage.None ||
                 (world is not null && FloorSitesUnderPieces.Covers(world, marker.AnchorX, marker.AnchorY, marker.Type)));
        }
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<MapConstructionChangedEvent>(this.OnMapConstructionChangedEvent));

    private void KeepLocked(in ConstructionMarker marker, ChunkWorld2D? world)
    {
        _markers.Apply(in marker);
        if (world is null || marker.IsDeconstruction)
        {
            return;
        }

        if (marker.Stage is ConstructionStage.Blueprint or ConstructionStage.Frame)
        {
            float work = _structures.Current is { } catalog && catalog.TryGet(marker.Type, out StructureDefinition definition)
                ? definition.WorkAmount
                : 0f;
            world.SiteBook.ImportSite(marker.Type, marker.Rotation, new Footprint(marker.AnchorX, marker.AnchorY, marker.Width, marker.Height), marker.Stage, marker.Progress * work);
        }
        else
        {
            _ = world.SiteBook.ForgetSite(marker.AnchorX, marker.AnchorY);
        }
    }

    /// <summary>Refreshes site markers from a chunk delta just imported.</summary>
    public void OnChunkDeltaImportedLocked(ChunkDelta delta)
    {
        if (_structures.Current is { } catalog)
        {
            _markers.ReplaceChunkSites(delta.ChunkX, delta.ChunkY, delta.Buildings.Sites, catalog);
        }
    }
}

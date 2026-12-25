// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Contracts.Maps.C2S;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// Building (ADR-045, ADR-092): the construction markers, placement previews, the requests that change structures and
/// the room indicator. Nothing here mutates authoritative state.
/// </summary>
internal sealed class BuildingSession : SessionFeature
{
    private RoomCosinessIndex? _cosiness;
    private ChunkWorld2D? _cosinessWorld;

    private readonly List<ConstructionMarker> _markerScratch = [];
    private readonly ReplicatedWorld _world;
    private readonly LocalAvatar _avatar;
    private readonly LocalPlayerState _local;
    private readonly SyncedStructureCatalog _structures;
    private readonly SyncedItemCatalog _items;
    private readonly InventorySession _inventory;
    private readonly ConstructionSession _construction;
    private readonly ServerConnection _connection;
    private readonly GameplayCommandSender _commands;
    private readonly OwnActs _acts;
    private readonly SessionFeedback _feedback;
    private readonly Func<IReadOnlyList<RemoteEntityView>> _remotes;
    private readonly Func<WorldBossView> _worldBoss;

    /// <summary>Initializes the session.</summary>
    public BuildingSession(
        ReplicatedWorld world,
        LocalAvatar avatar,
        LocalPlayerState local,
        SyncedStructureCatalog structures,
        SyncedItemCatalog items,
        InventorySession inventory,
        ConstructionSession construction,
        ServerConnection connection,
        GameplayCommandSender commands,
        OwnActs acts,
        SessionFeedback feedback,
        Func<IReadOnlyList<RemoteEntityView>> remotes,
        Func<WorldBossView> worldBoss)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _avatar = avatar ?? throw new ArgumentNullException(nameof(avatar));
        _local = local ?? throw new ArgumentNullException(nameof(local));
        _structures = structures ?? throw new ArgumentNullException(nameof(structures));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _construction = construction ?? throw new ArgumentNullException(nameof(construction));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _commands = commands ?? throw new ArgumentNullException(nameof(commands));
        _acts = acts ?? throw new ArgumentNullException(nameof(acts));
        _feedback = feedback ?? throw new ArgumentNullException(nameof(feedback));
        _remotes = remotes ?? throw new ArgumentNullException(nameof(remotes));
        _worldBoss = worldBoss ?? throw new ArgumentNullException(nameof(worldBoss));
    }

    /// <summary>Forgets every marker.</summary>
    public void ClearLocked() => _construction.ClearLocked();

    private bool CanSend => _avatar.IsReady && _connection.Tcp is { IsConnected: true };

    /// <inheritdoc/>
    public void CopyConstructionMarkers(List<ConstructionMarker> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        lock (_world.Gate)
        {
            _construction.CopyMarkersLocked(destination);
        }
    }

    /// <inheritdoc/>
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
        IReadOnlyList<RemoteEntityView> remotes = _remotes();
        Vector2 local = _avatar.Position;

        lock (_world.Gate)
        {
            if (_world.ChunkWorld is null)
            {
                return BuildOutcomeCode.NotFound;
            }

            return _construction.PreviewLocked(_world.ChunkWorld, catalog, remotes, local, _avatar.TileSize, tileX, tileY, type, rotation);
        }
    }

    /// <summary>Gets the cosiness level of the room the player stands in, when it is theirs or nobody's (ADR-092).</summary>
    public byte CosinessLevel
    {
        get
        {
            lock (_world.Gate)
            {
                ChunkWorld2D? world = _world.ChunkWorld;
                if (world is null || _structures.Current is not { } catalog || _world.Simulation is null || !_world.Simulation.Entities.IsAlive(_avatar.Entity))
                {
                    return 0;
                }

                if (!ReferenceEquals(world, _cosinessWorld))
                {
                    _cosiness = new RoomCosinessIndex(world.Buildings, world.Construction);
                    _cosinessWorld = world;
                }

                Vector2 pos = _world.Simulation.History.GetInterpolatedPosition(_avatar.Entity);
                RoomCosiness room = _cosiness!.Get(
                    (int)MathF.Floor(pos.X / _avatar.TileSize), (int)MathF.Floor(pos.Y / _avatar.TileSize), catalog);
                return room.OwnerId == 0 || room.OwnerId == StructureOwners.OwnerIdOf(_avatar.CharacterId) ? room.Level : (byte)0;
            }
        }
    }

    /// <inheritdoc/>
    public bool TryDemolishStructure(Vector2 aimWorldPosition, out (int ChunkX, int ChunkY) modifiedChunk)
    {
        modifiedChunk = default;
        if (!_avatar.IsReady || _world.ChunkWorld is null)
        {
            return false;
        }

        int tx = (int)MathF.Floor(aimWorldPosition.X / _avatar.TileSize);
        int ty = (int)MathF.Floor(aimWorldPosition.Y / _avatar.TileSize);
        bool hasStructure = _world.ChunkWorld.Buildings.TryGetStructure(tx, ty, out StructureTile existing) &&
            existing.Type != StructureKind.None;

        // A blueprint / frame (synced through chunk deltas) is cancelled by the same request.
        if (!hasStructure && !_world.ChunkWorld.Construction.IsReserved(tx, ty))
        {
            return false;
        }

        modifiedChunk = (Chunk2D.ToChunkCoord(tx), Chunk2D.ToChunkCoord(ty));
        if (_connection.IsConnected)
        {
            _acts.BeginAtTile(PlayerAct.Fell, tx, ty);
            _ = _commands.SendStructureDemolishAsync(tx, ty);
            return true;
        }

        lock (_world.Gate)
        {
            if (_world.ChunkWorld.Buildings.TryDemolishStructure(tx, ty))
            {
                _world.DirtyChunks.Add(modifiedChunk);
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructure(int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.CanSend || structureType == StructureKind.None)
        {
            return false;
        }

        if (_structures.Current is not { } catalog || !catalog.TryGet(structureType, out StructureDefinition def))
        {
            return false;
        }

        if (!this.MayPlace(structureType, def.ToolTier) && !this.TakesUpByHand(tileX, tileY, def))
        {
            this.SayToolMissing();
            return false;
        }

        if (this.IsRefusedByWorldBoss([(tileX, tileY)]))
        {
            return false;
        }

        _acts.BeginAtTile(ItemActRules.OfStructure(structureType), tileX, tileY);
        _ = _commands.SendStructurePlaceAsync(tileX, tileY, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryPlaceStructureBatch(ReadOnlySpan<(int X, int Y)> tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North)
    {
        if (!this.CanSend || structureType == StructureKind.None ||
            tiles.IsEmpty || tiles.Length > MapStructurePlaceBatch.MaxTiles)
        {
            return false;
        }

        if (_structures.Current is not { } catalog || !catalog.TryGet(structureType, out StructureDefinition def))
        {
            return false;
        }

        if (!this.MayPlace(structureType, def.ToolTier) && !this.TakesUpByHand(tiles, def))
        {
            this.SayToolMissing();
            return false;
        }

        if (this.IsRefusedByWorldBoss(tiles))
        {
            return false;
        }

        int[] xs = new int[tiles.Length];
        int[] ys = new int[tiles.Length];
        for (int i = 0; i < tiles.Length; i++)
        {
            xs[i] = tiles[i].X;
            ys[i] = tiles[i].Y;
        }

        _acts.BeginAtTile(ItemActRules.OfStructure(structureType), xs[0], ys[0]);
        _ = _commands.SendStructurePlaceBatchAsync(xs, ys, structureType, rotation);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleDoor(int tileX, int tileY)
    {
        if (!this.CanSend ||
            !_world.ChunkWorld!.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || st.Category != StructureCategory.Door)
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Reach, tileX, tileY);
        _ = _commands.SendDoorToggleAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryRepairStructure(int tileX, int tileY)
    {
        if (!this.CanSend || _world.ChunkWorld is null ||
            !_world.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || !st.IsOccupied)
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Hammer, tileX, tileY, mends: true);
        _ = _commands.SendStructureRepairAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUninstallStructure(int tileX, int tileY)
    {
        if (!this.CanSend || _world.ChunkWorld is null ||
            !_world.ChunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile st) || !st.IsOccupied)
        {
            return false;
        }

        _acts.BeginAtTile(PlayerAct.Fell, tileX, tileY);
        _ = _commands.SendStructureUninstallAsync(tileX, tileY);
        return true;
    }

    /// <inheritdoc/>
    public bool TryToggleNoRoof(int tileX, int tileY, bool noRoof)
    {
        if (!this.CanSend || _world.ChunkWorld is null)
        {
            return false;
        }

        _ = _commands.SendRoofToggleAsync(tileX, tileY, noRoof);
        return true;
    }

    /// <inheritdoc/>
    public bool TryUpdateBuildPermission(string targetCharacterName, bool allow)
    {
        if (!this.CanSend || string.IsNullOrWhiteSpace(targetCharacterName))
        {
            return false;
        }

        _ = this.UpdateBuildPermissionAsync(_connection.Tcp!, targetCharacterName, allow);
        return true;
    }

    /// <summary>What the player is told about the server's answer to <c>/trust</c> or <c>/untrust</c>.</summary>
    internal static HudNotice TrustAnswer(OpStatus status, string name, bool allow) => status switch
    {
        OpStatus.Ok => HudNotice.Info(GameText.Format(allow ? "build.trust.granted" : "build.trust.removed", new TextArg("name", name))),
        OpStatus.NotFound => HudNotice.Warning(GameText.Format("build.trust.not_online", new TextArg("name", name))),
        OpStatus.Invalid => HudNotice.Warning(GameText.Get("build.trust.invalid")),
        OpStatus.Forbidden => HudNotice.Warning(GameText.Get("build.trust.dead")),
        OpStatus.RateLimited => HudNotice.Warning(GameText.Get(RequestRejections.TooFastKey)),
        OpStatus.OutOfRange or OpStatus.InventoryFull or OpStatus.Conflict or OpStatus.EnhancementFailed or _ =>
            HudNotice.Warning(GameText.Get("build.trust.failed")),
    };

    internal async Task UpdateBuildPermissionAsync(TcpSession tcp, string name, bool allow)
    {
        using PacketScope<MapBuildPermissionUpdate> lease = PacketFactory<MapBuildPermissionUpdate>.Acquire();
        lease.Value.TargetCharacterName = name;
        lease.Value.Allow = allow;
        RequestOptions options = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);
        OpStatus status;
        try
        {
            using MutationResult answer = await tcp.RequestAsync<MutationResult>(
                lease.Value, options, static r => r.RequestOpCode == MapOpCode.BuildPermissionUpdate, CancellationToken.None).ConfigureAwait(false);
            status = answer.Status;
        }
        catch (RequestRejectedException ex)
        {
            status = RequestRejections.StatusOf(ex, OpStatus.Invalid);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            status = OpStatus.Conflict; // No answer, or the connection dropped: nothing is known to have changed.
        }

        _feedback.Notify(TrustAnswer(status, name, allow));
    }

    /// <summary>
    /// Returns whether a placement aimed at <paramref name="aimWorldPosition"/> is within build reach, measured as the server
    /// measures it (<c>AuthoritativeWorld.IsWithinInteractRangeLocked</c>): player centre to the aimed tile's centre, at most
    /// <paramref name="reachTiles"/> tiles (<c>structures.json → placementReachTiles</c>).
    /// </summary>
    public static bool IsPlacementInReach(Vector2 playerPos, Vector2 aimWorldPosition, float tileSize, float reachTiles)
    {
        Vector2 tileCentre = new(
            (MathF.Floor(aimWorldPosition.X / tileSize) + 0.5f) * tileSize,
            (MathF.Floor(aimWorldPosition.Y / tileSize) + 0.5f) * tileSize);
        float maxDist = reachTiles * tileSize;
        return Vector2.DistanceSquared(playerPos, tileCentre) <= maxDist * maxDist;
    }

    public void OnMapConstructionChanged(MapConstructionChanged pkt)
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

    public void ApplyConstructionMarker(ConstructionMarker marker)
    {
        lock (_world.Gate)
        {
            ChunkWorld2D? world = _world.ChunkWorld;
            bool had = world is not null && MapMutationApplier.HasWallLikeSiteAt(world, marker.AnchorX, marker.AnchorY);
            _construction.ApplyMarkerLocked(in marker, world, _structures.Current);
            if (world is not null && had != MapMutationApplier.HasWallLikeSiteAt(world, marker.AnchorX, marker.AnchorY))
            {
                MapMutationApplier.QueueChunksAround(_world.ChangedMeshChunks, marker.AnchorX, marker.AnchorY, 1);
            }
        }
    }

    /// <summary>Refreshes site markers from a chunk delta just imported under the world lock.</summary>
    public void OnChunkDeltaImportedLocked(ChunkDelta delta) => _construction.OnChunkDeltaImportedLocked(delta, _structures.Current);

    // ADR-102 D7: the server refuses to build around the boss's spot without a word, so the reason is said here. A batch
    // that is only partly inside still goes out: the server places the rest.
    private bool MayPlace(StructureKind type, byte toolTier)
    {
        lock (_world.Gate)
        {
            return _items.Rules.CanPlaceStructure(
                _inventory.Container.Slots, _inventory.SelectedSlot, type, toolTier, (_local.Traits & CharacterTraits.CreativeMode) != 0);
        }
    }

    // An open frame of a piece built from its own kit is taken up without a tool; whose it may be, the server judges.
    private bool TakesUpByHand(int tileX, int tileY, StructureDefinition piece)
    {
        lock (_world.Gate)
        {
            if (!_items.Rules.IsBuiltFromItsKit(piece.Type, piece.Cost))
            {
                return false;
            }

            _construction.CopyMarkersLocked(_markerScratch);
            foreach (ConstructionMarker marker in _markerScratch)
            {
                if (marker.Type == piece.Type && !marker.IsDeconstruction && marker.Stage != ConstructionStage.Removed &&
                    tileX >= marker.AnchorX && tileX < marker.AnchorX + marker.Width &&
                    tileY >= marker.AnchorY && tileY < marker.AnchorY + marker.Height)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private bool TakesUpByHand(ReadOnlySpan<(int X, int Y)> tiles, StructureDefinition piece)
    {
        foreach ((int x, int y) in tiles)
        {
            if (this.TakesUpByHand(x, y, piece))
            {
                return true;
            }
        }

        return false;
    }

    private void SayToolMissing() => _feedback.Notify(HudNotice.Warning(GameText.Get("refusal.place.no_tool")));

    private bool IsRefusedByWorldBoss(ReadOnlySpan<(int X, int Y)> tiles)
    {
        WorldBossView boss = _worldBoss();
        if (!boss.IsOnMap || _world.ChunkWorld is not { } world)
        {
            return false;
        }

        int inside = 0;
        foreach ((int x, int y) in tiles)
        {
            inside += boss.ForbidsBuilding(x, y, world.TileSize) ? 1 : 0;
        }

        if (inside > 0)
        {
            _feedback.Notify(HudNotice.Info(GameText.Get("world_boss.no_building")));
        }

        return inside == tiles.Length;
    }

    /// <inheritdoc/>
    public override void Subscribe(TcpSession tcp, CompositeSubscription subscriptions) =>
        subscriptions.Add(tcp.On<MapConstructionChanged>(this.OnMapConstructionChanged));
}

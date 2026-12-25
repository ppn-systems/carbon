// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Rooms;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Props;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Items.Catalog.Tools;
using Carbon.Maps.Props.Growth;
using Carbon.Desktop.Abstractions.Configuration.Synced;

namespace Carbon.Desktop.Networking.World;

/// <summary>
/// Applies authoritative map mutations (prop durability, structure placement and door state) to the client world and
/// queues the feedback they cause: dirty chunks for re-baking, prop impact VFX, floating combat text and tool-tier HUD
/// warnings (audit round 2, SRP-1). The caller holds the session's world gate; the output lists are the session's own.
/// </summary>
internal sealed class MapMutationApplier
{
    private readonly List<(int ChunkX, int ChunkY)> _dirtyChunks;
    private readonly List<(int ChunkX, int ChunkY)> _meshChunks;
    private readonly List<(int X, int Y)> _roomTiles = new(64);
    private readonly List<(int X, int Y)> _roomTilesAfter = new(64);
    private readonly List<TileChange> _changes = new(32);
    private readonly MapTile[] _tilesBefore = new MapTile[Chunk2D.Size * Chunk2D.Size];
    private readonly List<PropImpactEvent> _propImpactEvents;
    private readonly List<CombatFeedbackEvent> _combatEvents;
    private readonly List<HudNotice> _hudNotifications;
    private readonly RefusedBlowNotice _refusedBlows = new();

    /// <summary>Initializes a new instance of the <see cref="MapMutationApplier"/> class.</summary>
    /// <param name="dirtyChunks">Receives the chunks whose map picture a change alters.</param>
    /// <param name="meshChunks">Receives the chunks whose baked terrain mesh a change alters, each exactly.</param>
    /// <param name="propImpactEvents">Receives one impact event per prop state change.</param>
    /// <param name="combatEvents">Receives floating damage numbers and tool warnings.</param>
    /// <param name="hudNotifications">Receives tool-tier and tool-misuse warnings.</param>
    public MapMutationApplier(
        List<(int ChunkX, int ChunkY)> dirtyChunks,
        List<(int ChunkX, int ChunkY)> meshChunks,
        List<PropImpactEvent> propImpactEvents,
        List<CombatFeedbackEvent> combatEvents,
        List<HudNotice> hudNotifications)
    {
        _dirtyChunks = dirtyChunks;
        _meshChunks = meshChunks;
        _propImpactEvents = propImpactEvents;
        _combatEvents = combatEvents;
        _hudNotifications = hudNotifications;
    }

    /// <summary>Applies a prop durability/destruction update and queues its impact feedback.</summary>
    /// <param name="world">The client world.</param>
    /// <param name="tileX">World tile X of the prop.</param>
    /// <param name="tileY">World tile Y of the prop.</param>
    /// <param name="durability">Authoritative remaining durability.</param>
    /// <param name="isDestroyed">Whether the prop was destroyed.</param>
    /// <param name="stage">The tree growth stage (ADR-040); a change to a stump is the tree being felled.</param>
    /// <param name="inventory">The local player's inventory (the held tool decides tier warnings).</param>
    /// <param name="selectedSlot">The selected hotbar slot.</param>
    /// <param name="items">The synced item catalog whose rules evaluate the strike.</param>
    /// <param name="heroCouldStrike">Whether the tile is near enough for the hero to have struck it; only then is a warning about the held item theirs.</param>
    public void ApplyPropChanged(
        ChunkWorld2D world,
        int tileX,
        int tileY,
        float durability,
        bool isDestroyed,
        TreeGrowthStage stage,
        InventoryContainer inventory,
        byte selectedSlot,
        SyncedItemCatalog items,
        bool heroCouldStrike)
    {
        if (world.TrySetPropStateAt(
            tileX,
            tileY,
            durability,
            isDestroyed,
            stage,
            out MapProp previous,
            out MapProp updated))
        {
            // The terrain mesh draws no prop, and the map draws only a tree's canopy: a hit that keeps it dirties nothing.
            if (ShowsCanopy(in previous) != ShowsCanopy(in updated))
            {
                _dirtyChunks.Add((Chunk2D.ToChunkCoord(tileX), Chunk2D.ToChunkCoord(tileY)));
            }

            // ADR-040: a felled tree becomes a stump (it breaks like a destroyed prop); planting or growth skips hit VFX.
            bool felled = updated.GrowthStage == TreeGrowthStage.Stump && previous.GrowthStage != TreeGrowthStage.Stump;
            bool appearedOrRevived = previous.Type == MapPropKind.None || (!isDestroyed && previous.Destructibility.IsDestroyed);
            if (appearedOrRevived || (!felled && updated.GrowthStage != previous.GrowthStage))
            {
                return;
            }

            isDestroyed |= felled;
            float prevDur = previous.Destructibility.CurrentDurability;
            float nextDur = felled ? 0f : updated.Destructibility.CurrentDurability;
            float damageDealt = MathF.Max(0f, prevDur - nextDur);
            bool wasTierBlocked = !isDestroyed &&
                damageDealt <= 0.01f &&
                previous.Destructibility.IsDestructible;

            Vector2 worldPos = updated.WorldPosition;
            _propImpactEvents.Add(new PropImpactEvent(
                tileX,
                tileY,
                worldPos,
                updated.Type,
                updated.Category,
                damageDealt,
                nextDur,
                updated.Destructibility.MaxDurability,
                updated.Destructibility.HarvestTier,
                isDestroyed,
                wasTierBlocked));

            if (wasTierBlocked && heroCouldStrike)
            {
                ItemSlot activeSlot = inventory.GetSlot(selectedSlot);
                ToolTargetKind kind = updated.Category == PropCategory.Mineral
                    ? ToolTargetKind.Mineral
                    : ToolTargetKind.Flora;
                PropStrikeEvaluation eval = ToolUsagePolicy.EvaluatePropStrike(
                    items.Rules,
                    in activeSlot,
                    kind,
                    updated.Destructibility.HarvestTier);
                string warn = eval.Outcome != ToolStrikeOutcome.Optimal
                    ? ToolWarningText.Describe(eval.Outcome, updated.Destructibility.HarvestTier)
                    : ToolWarningText.Describe(ToolStrikeOutcome.InsufficientTier, updated.Destructibility.HarvestTier);
                _combatEvents.Add(new CombatFeedbackEvent(worldPos, 0f, IsCritical: false, IsHeal: false, Label: warn));
                _hudNotifications.Add(HudNotice.Warning(warn));
            }
            else if (damageDealt > 0.5f)
            {
                ItemSlot activeSlot = inventory.GetSlot(selectedSlot);
                ToolTargetKind kind = updated.Category == PropCategory.Mineral
                    ? ToolTargetKind.Mineral
                    : ToolTargetKind.Flora;
                PropStrikeEvaluation eval = ToolUsagePolicy.EvaluatePropStrike(
                    items.Rules,
                    in activeSlot,
                    kind,
                    updated.Destructibility.HarvestTier);
                _combatEvents.Add(new CombatFeedbackEvent(
                    worldPos,
                    damageDealt,
                    IsCritical: isDestroyed,
                    IsHeal: false));
                if (heroCouldStrike && eval.Outcome == ToolStrikeOutcome.SwordMisuseOnWood)
                {
                    _hudNotifications.Add(HudNotice.Warning(ToolWarningText.Describe(eval.Outcome, updated.Destructibility.HarvestTier)));
                }
            }
        }
    }

    // The baker shades the ground from the tiles this far around it.
    private const int GroundMeshSpan = 2;

    /// <summary>
    /// Imports the delta that answers a structure push. The push already applied what it named, so only the tiles that
    /// differ from the client's world queue their chunks: the picture equals a full rebuild without baking the rest.
    /// </summary>
    /// <param name="world">The client world.</param>
    /// <param name="delta">The chunk's delta as the server sent it.</param>
    public void ApplyChunkRefresh(ChunkWorld2D world, ChunkDelta delta)
    {
        int baseX = delta.ChunkX * Chunk2D.Size;
        int baseY = delta.ChunkY * Chunk2D.Size;
        _changes.Clear();
        _roomTiles.Clear();
        _roomTilesAfter.Clear();
        for (int index = 0; index < _tilesBefore.Length; index++)
        {
            int x = baseX + (index % Chunk2D.Size);
            int y = baseY + (index / Chunk2D.Size);
            _tilesBefore[index] = world.PeekTileAtWorld(x, y);

            bool had = world.Buildings.TryGetStructure(x, y, out StructureTile before) && before.IsOccupied;
            bool has = delta.Structures.TryGetValue(index, out StructureTile after) && after.IsOccupied;
            _ = world.Construction.TryGetRecord(x, y, out StructureRecord recordBefore);
            _ = delta.StructureRecords.TryGetValue(index, out StructureRecord recordAfter);

            // A site the client only learns of here: the doors and walls beside it turn towards it.
            bool siteAfter = delta.Sites.TryGetValue(index, out ConstructionSite? site) && IsWallLike(site.Type);
            if (HasWallLikeSiteAt(world, x, y) != siteAfter)
            {
                this.QueueMeshesAround(x, y, 1);
            }

            if (Picture(had, in before, in recordBefore) == Picture(has, in after, in recordAfter) &&
                world.Buildings.IsNoRoofAt(x, y) == delta.NoRoofTiles.Contains(index))
            {
                continue;
            }

            bool boundary = world.Buildings.IsRoomBoundaryAt(x, y) !=
                (has && !after.IsDestroyed && after.Category is StructureCategory.Wall or StructureCategory.Door);
            bool support = world.Buildings.SupportsRoofAt(x, y) != (has && after.SupportsRoof);
            // Furniture on a bridge keeps the bridge beneath it, and the run is read through it.
            bool alongRuns = (had && IsReadAlongRuns(before.Type)) || (has && IsReadAlongRuns(after.Type)) ||
                IsReadAlongRuns(recordBefore.FloorBeneath) || IsReadAlongRuns(recordAfter.FloorBeneath);
            _changes.Add(new TileChange(x, y, alongRuns ? Chunk2D.Size : support ? RoomDetector.RoofTintReach : 1, boundary));

            // The rooms around are only known before the change that opens them.
            if (boundary)
            {
                world.Buildings.CollectRoomsBeside(x, y, _roomTiles);
            }
        }

        if (!world.ImportDelta(delta))
        {
            return;
        }

        // The map also draws the trees a delta carries.
        this.QueueMap(delta.ChunkX, delta.ChunkY);
        foreach (TileChange change in _changes)
        {
            this.QueueMapAround(change.X, change.Y);
            this.QueueMeshesAround(change.X, change.Y, change.Reach);
            if (change.BoundaryChanged)
            {
                world.Buildings.CollectRoomsBeside(change.X, change.Y, _roomTilesAfter);
            }
        }

        foreach ((int x, int y) in _roomTiles)
        {
            this.QueueMeshesAround(x, y, 1);
        }

        foreach ((int x, int y) in _roomTilesAfter)
        {
            this.QueueMeshesAround(x, y, 1);
        }

        for (int index = 0; index < _tilesBefore.Length; index++)
        {
            int x = baseX + (index % Chunk2D.Size);
            int y = baseY + (index / Chunk2D.Size);
            if (world.PeekTileAtWorld(x, y) != _tilesBefore[index])
            {
                this.QueueMapAround(x, y);
                this.QueueMeshesAround(x, y, GroundMeshSpan);
            }
        }
    }

    // What the terrain mesh draws of a tile: damage that leaves a structure standing, and its owner, are not drawn.
    private static (StructureKind, DoorState, bool, StructureKind, StructureRotation, byte, byte) Picture(
        bool occupied, in StructureTile tile, in StructureRecord record) =>
        (occupied ? tile.Type : StructureKind.None,
            occupied ? tile.DoorState : default,
            occupied && tile.IsDestroyed,
            record.FloorBeneath,
            record.Rotation,
            record.AnchorOffsetX,
            record.AnchorOffsetY);

    private void QueueMapAround(int tileX, int tileY)
    {
        for (int cy = Chunk2D.ToChunkCoord(tileY - 1); cy <= Chunk2D.ToChunkCoord(tileY + 1); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(tileX - 1); cx <= Chunk2D.ToChunkCoord(tileX + 1); cx++)
            {
                this.QueueMap(cx, cy);
            }
        }
    }

    private void QueueMap(int chunkX, int chunkY)
    {
        if (!_dirtyChunks.Contains((chunkX, chunkY)))
        {
            _dirtyChunks.Add((chunkX, chunkY));
        }
    }

    // A mesh draws its own tiles, but walls, floors and doors join across a border, and the roof tint reaches further.
    // Chest halves and bridge direction are read along whole runs, so those reach a chunk.
    private void QueueMeshes(ChunkWorld2D world, int tileX, int tileY, bool wasBoundary, bool wasSupport, bool alongRuns)
    {
        bool boundaryChanged = wasBoundary != world.Buildings.IsRoomBoundaryAt(tileX, tileY);
        bool supportChanged = wasSupport != world.Buildings.SupportsRoofAt(tileX, tileY);
        int reach = supportChanged ? RoomDetector.RoofTintReach : 1;
        this.QueueMeshesAround(tileX, tileY, alongRuns ? Chunk2D.Size : reach);
        if (!boundaryChanged)
        {
            return;
        }

        world.Buildings.CollectRoomsBeside(tileX, tileY, _roomTiles);
        foreach ((int x, int y) in _roomTiles)
        {
            this.QueueMeshesAround(x, y, 1);
        }
    }

    private void QueueMeshesAround(int tileX, int tileY, int reach) => QueueChunksAround(_meshChunks, tileX, tileY, reach);

    /// <summary>Adds the chunks within <paramref name="reach"/> tiles of a tile that <paramref name="chunks"/> lacks.</summary>
    internal static void QueueChunksAround(List<(int ChunkX, int ChunkY)> chunks, int tileX, int tileY, int reach)
    {
        for (int cy = Chunk2D.ToChunkCoord(tileY - reach); cy <= Chunk2D.ToChunkCoord(tileY + reach); cy++)
        {
            for (int cx = Chunk2D.ToChunkCoord(tileX - reach); cx <= Chunk2D.ToChunkCoord(tileX + reach); cx++)
            {
                if (!chunks.Contains((cx, cy)))
                {
                    chunks.Add((cx, cy));
                }
            }
        }
    }

    /// <summary>Gets whether a site the doors and walls beside it turn towards is anchored on the tile.</summary>
    internal static bool HasWallLikeSiteAt(ChunkWorld2D world, int tileX, int tileY) =>
        world.Construction.TryGetSiteAt(tileX, tileY, out int anchorX, out int anchorY, out ConstructionSite site) &&
        anchorX == tileX && anchorY == tileY && IsWallLike(site.Type);

    // The site kinds the structure baker connects to, as it connects to the finished wall.
    private static bool IsWallLike(StructureKind kind) => kind is StructureKind.WoodWall or StructureKind.StoneWall or
        StructureKind.SandstoneWall or StructureKind.MetalWall or StructureKind.WoodDoor or StructureKind.StoneDoor or
        StructureKind.MetalDoor or StructureKind.RoofPillar;

    private static bool IsReadAlongRuns(StructureKind kind) => kind is StructureKind.WoodChest or StructureKind.WoodBridge;

    private static bool ShowsCanopy(in MapProp prop) => MapProp.IsTree(prop.Type) && prop.HasCanopy;

    /// <summary>Applies a structure placement, demolition (<paramref name="structureType"/> 0) or door state.</summary>
    /// <param name="world">The client world.</param>
    /// <param name="tileX">World tile X of the structure.</param>
    /// <param name="tileY">World tile Y of the structure.</param>
    /// <param name="structureType">The <see cref="StructureKind"/> now on the tile, or 0 when it was demolished.</param>
    /// <param name="doorState">The authoritative door state for a door structure.</param>
    /// <param name="isDamaged">Whether this structure change resulted from monster/player damage rather than placement or repair.</param>
    /// <param name="answersBlowAt">
    /// When the hero has just swung at this tile, the time on the session's clock in seconds: a structure that arrives
    /// unchanged and undamaged then resisted the blow (ADR-136 D2), as a prop does.
    /// </param>
    /// <param name="noRoof">Whether the tile is marked as open to the sky; the server says so with every push.</param>
    public void ApplyStructureChanged(
        ChunkWorld2D world,
        int tileX,
        int tileY,
        byte structureType,
        byte doorState,
        bool isDamaged = false,
        double? answersBlowAt = null,
        bool noRoof = false)
    {
        // The mark is part of the tile's state and stands on bare ground too.
        bool marked = world.Buildings.SetNoRoof(tileX, tileY, noRoof);
        if (marked)
        {
            this.QueueMapAround(tileX, tileY);
            this.QueueMeshesAround(tileX, tileY, 1);
        }

        bool unchanged = structureType != 0 &&
            world.Buildings.TryGetStructure(tileX, tileY, out StructureTile existing) &&
            existing.IsOccupied &&
            !existing.IsDestroyed &&
            existing.Type == (StructureKind)structureType &&
            (byte)existing.DoorState == doorState;
        unchanged &= !marked;
        if (unchanged && !isDamaged && answersBlowAt is double now && _refusedBlows.TryTake(now, out HudNotice refused))
        {
            _hudNotifications.Add(refused);
        }

        if (unchanged && isDamaged)
        {
            Vector2 impactPos = new((tileX + 0.5f) * world.TileSize, (tileY + 0.5f) * world.TileSize);
            _propImpactEvents.Add(new PropImpactEvent(
                tileX,
                tileY,
                impactPos,
                MapPropKind.None,
                PropCategory.Structure,
                DamageDealt: 10f,
                CurrentDurability: 1f,
                MaxDurability: 100f,
                HarvestTier: 0,
                IsDestroyed: false,
                WasTierBlocked: false));
            return;
        }

        int cx = Chunk2D.ToChunkCoord(tileX);
        int cy = Chunk2D.ToChunkCoord(tileY);
        int lx = tileX - (cx * Chunk2D.Size);
        int ly = tileY - (cy * Chunk2D.Size);
        _dirtyChunks.Add((cx, cy));
        if (lx == 0)
        {
            _dirtyChunks.Add((cx - 1, cy));
        }
        else if (lx == Chunk2D.Size - 1)
        {
            _dirtyChunks.Add((cx + 1, cy));
        }

        if (ly == 0)
        {
            _dirtyChunks.Add((cx, cy - 1));
        }
        else if (ly == Chunk2D.Size - 1)
        {
            _dirtyChunks.Add((cx, cy + 1));
        }

        bool wasBoundary = world.Buildings.IsRoomBoundaryAt(tileX, tileY);
        bool wasSupport = world.Buildings.SupportsRoofAt(tileX, tileY);

        // The rooms around are only known before the change that opens them, so they are read first.
        _roomTiles.Clear();
        bool stood = world.Buildings.TryGetStructure(tileX, tileY, out StructureTile before);
        _ = world.Construction.TryGetRecord(tileX, tileY, out StructureRecord recordBefore);
        (StructureKind, DoorState, bool, StructureKind, StructureRotation, byte, byte) pictureBefore = Picture(stood && before.IsOccupied, in before, in recordBefore);
        if (!stood || before.Type != (StructureKind)structureType)
        {
            world.Buildings.CollectRoomsBeside(tileX, tileY, _roomTiles);
        }

        if (structureType == 0)
        {
            _ = world.Buildings.TryDemolishStructure(tileX, tileY);
        }
        else
        {
            world.Buildings.ForcePlaceStructure(tileX, tileY, (StructureKind)structureType);

            // The fresh tile is closed and unlit; each setter acts only on its own kind of structure.
            _ = world.Buildings.SetDoorState(tileX, tileY, (DoorState)doorState, out _);
            _ = world.Buildings.SetFurnaceLit(tileX, tileY, doorState == (byte)DoorState.Open, out _);
        }

        // A repair sends the structure again for every step of its health: a picture that stays needs no new mesh.
        bool stands = world.Buildings.TryGetStructure(tileX, tileY, out StructureTile after) && after.IsOccupied;
        _ = world.Construction.TryGetRecord(tileX, tileY, out StructureRecord recordAfter);
        if (Picture(stands, in after, in recordAfter) != pictureBefore)
        {
            bool alongRuns = IsReadAlongRuns(before.Type) || IsReadAlongRuns((StructureKind)structureType);
            this.QueueMeshes(world, tileX, tileY, wasBoundary, wasSupport, alongRuns);
        }

        if (isDamaged)
        {
            Vector2 worldPos = new((tileX + 0.5f) * world.TileSize, (tileY + 0.5f) * world.TileSize);
            _propImpactEvents.Add(new PropImpactEvent(
                tileX,
                tileY,
                worldPos,
                MapPropKind.None,
                PropCategory.Structure,
                DamageDealt: 10f,
                CurrentDurability: structureType == 0 ? 0f : 1f,
                MaxDurability: 100f,
                HarvestTier: 0,
                IsDestroyed: structureType == 0,
                WasTierBlocked: false));
        }
    }

    private readonly record struct TileChange(int X, int Y, int Reach, bool BoundaryChanged);
}

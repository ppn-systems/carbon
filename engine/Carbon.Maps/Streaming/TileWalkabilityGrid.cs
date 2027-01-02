// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Navigation;
using Carbon.Maps.Streaming.PropEditing;
using Carbon.Physics.Obstacles;

namespace Carbon.Maps.Streaming;

/// <summary>
/// Spatial navigation grid resolving terrain walkability, pathfinding traversal costs,
/// natural obstacles, constructed buildings, and cliffs.
/// Zero heap allocations during gameplay queries.
/// </summary>
public sealed class TileWalkabilityGrid : ITileWalkabilityGrid
{
    private readonly TileGround _ground;
    private readonly PieceStore _pieces;
    private readonly BridgeDecks _decks;
    private readonly WorldProps _props;
    private readonly CliffSurface _surface;
    private readonly MaskedGrid?[] _waterGrids = new MaskedGrid?[32];
    private MaskedGrid? _firewalkerGrid;
    private MaskedGrid? _firewalkerJumperGrid;
    private MaskedGrid? _landJumperGrid;
    private MaskedGrid? _swimmerJumperGrid;

    internal TileWalkabilityGrid(TileGround ground, PieceStore pieces, BridgeDecks decks, WorldProps props, CliffSurface surface)
    {
        _ground = ground;
        _pieces = pieces;
        _decks = decks;
        _props = props;
        _surface = surface;
    }

    /// <inheritdoc/>
    public byte GetHeightLevel(int worldTileX, int worldTileY) =>
        _ground.PeekTile(worldTileX, worldTileY).HeightLevel;

    /// <inheritdoc/>
    public byte GetSurfaceHeightLevel(float worldX, float worldY, float tileSize) =>
        _surface.HeightLevelAt(new Vector2(worldX, worldY));

    /// <inheritdoc/>
    public TileWalkability GetWalkability(int worldTileX, int worldTileY) =>
        this.GetWalkability(worldTileX, worldTileY, _ground.PeekTile(worldTileX, worldTileY));

    private TileWalkability GetWalkability(int worldTileX, int worldTileY, in MapTile tile)
    {
        // 1. Check constructed buildings (highest priority)
        if (_pieces.TryGet(worldTileX, worldTileY, out StructureTile structure))
        {
            if (structure.IsSolid)
            {
                return TileWalkability.Impassable;
            }

            if (structure.Category == StructureCategory.Floor)
            {
                return TileWalkability.WalkableFast;
            }
        }

        // 2. Check solid physical natural props (trees, ores, boulders)
        if (_props.HasSolidPropAt(worldTileX, worldTileY))
        {
            return TileWalkability.Impassable;
        }

        // 3. Player bridges over rivers
        if (_decks.IsBridgeAt(worldTileX, worldTileY))
        {
            return TileWalkability.WalkableFast;
        }

        // 4. Natural terrain
        if (tile.IsSolid || tile.Biome is BiomeKind.DeepOcean)
        {
            return TileWalkability.Impassable;
        }

        if (tile.Biome is BiomeKind.ShallowWater or BiomeKind.MistySwamp)
        {
            return TileWalkability.WalkableSlow;
        }

        return TileWalkability.WalkableNormal;
    }

    /// <inheritdoc/>
    public bool IsClearToStandOn(int worldTileX, int worldTileY) =>
        this.IsWalkable(worldTileX, worldTileY) && this.LeavesRoomToStand(worldTileX, worldTileY);

    private bool LeavesRoomToStand(int worldTileX, int worldTileY) =>
        this.HoldsNothingButFloor(worldTileX, worldTileY) && !this.HoldsAThing(worldTileX, worldTileY - 1);

    // A fire, a stall, a table: what a figure drawn just south of it would cover. A wall is meant to be stood before.
    private bool HoldsAThing(int worldTileX, int worldTileY) =>
        _pieces.TryGet(worldTileX, worldTileY, out StructureTile structure) &&
        structure.Category is StructureCategory.Station or StructureCategory.Furniture;

    private bool HoldsNothingButFloor(int worldTileX, int worldTileY) =>
        !_pieces.TryGet(worldTileX, worldTileY, out StructureTile structure) ||
        structure.Category == StructureCategory.Floor;

    /// <inheritdoc/>
    public float GetMoveCost(int worldTileX, int worldTileY)
    {
        TileWalkability walkability = this.GetWalkability(worldTileX, worldTileY);
        return walkability switch
        {
            TileWalkability.Impassable => float.PositiveInfinity,
            TileWalkability.WalkableFast => 0.82f,
            TileWalkability.WalkableSlow => 1.7f,
            TileWalkability.WalkableNormal => 1.0f,
            _ => 1.0f
        };
    }

    /// <inheritdoc/>
    public ITileWalkabilityGrid ForTerrainMask(uint terrainMask)
    {
        if (TerrainMask.IsWaterBound(terrainMask))
        {
            int key = (int)((terrainMask & TerrainMask.WaterTiers) >> 24);
            return _waterGrids[key] ??= new MaskedGrid(this, (terrainMask & TerrainMask.WaterTiers) | TerrainMask.Grounded);
        }

        if (TerrainMask.IgnoresLava(terrainMask) && !TerrainMask.CanSwim(terrainMask))
        {
            return TerrainMask.IsJumping(terrainMask)
                ? (_firewalkerJumperGrid ??= new MaskedGrid(this, uint.MaxValue & ~(TerrainMask.Lava | TerrainMask.Grounded)))
                : (_firewalkerGrid ??= new MaskedGrid(this, uint.MaxValue & ~TerrainMask.Lava));
        }

        if (TerrainMask.IsJumping(terrainMask))
        {
            return TerrainMask.CanSwim(terrainMask)
                ? (_swimmerJumperGrid ??= new MaskedGrid(this, ~(TerrainMask.DeepWater | TerrainMask.Grounded)))
                : (_landJumperGrid ??= new MaskedGrid(this, uint.MaxValue & ~TerrainMask.Grounded));
        }

        return this;
    }

    /// <inheritdoc/>
    public bool IsLavaAt(Vector2 position)
    {
        (int x, int y) = TileSpace.TileOf(position, _ground.TileSize);
        MapTile tile = _ground.PeekTile(x, y);
        return BiomeLand.IsLava(in tile);
    }

    /// <inheritdoc/>
    public bool IsWalkable(int worldTileX, int worldTileY) =>
        this.GetWalkability(worldTileX, worldTileY) != TileWalkability.Impassable;

    /// <inheritdoc/>
    public bool CanTraverse(int fromX, int fromY, int toX, int toY) =>
        this.CanTraverse(fromX, fromY, toX, toY, uint.MaxValue);

    /// <summary>
    /// Gets whether one could step between two world positions: always inside one tile, never past the next tile, and to
    /// the next tile as <see cref="CanTraverse(int, int, int, int, uint)"/> allows.
    /// </summary>
    /// <param name="from">Where the collider stands.</param>
    /// <param name="to">Where it would step.</param>
    /// <param name="terrainMask">The mover's collision mask.</param>
    /// <returns><c>true</c> when the move is allowed.</returns>
    public bool CanStep(Vector2 from, Vector2 to, uint terrainMask)
    {
        (int fromX, int fromY) = TileSpace.TileOf(from, _ground.TileSize);
        (int toX, int toY) = TileSpace.TileOf(to, _ground.TileSize);
        int apart = Math.Max(Math.Abs(toX - fromX), Math.Abs(toY - fromY));
        return apart == 0 || (apart == 1 && this.CanTraverse(fromX, fromY, toX, toY, terrainMask));
    }

    /// <summary>
    /// Evaluates whether a collider with <paramref name="terrainMask"/> (see <see cref="TerrainMask"/>) may move
    /// between two tiles: a walker as before, a swimmer through deep water too, and a water creature only through the
    /// depth tiers it lives in (ADR-032 D14). Height steps and cliffs apply to all of them, except onto or off a deck.
    /// </summary>
    /// <param name="fromX">Source tile X.</param>
    /// <param name="fromY">Source tile Y.</param>
    /// <param name="toX">Target tile X.</param>
    /// <param name="toY">Target tile Y.</param>
    /// <param name="terrainMask">The mover's collision mask.</param>
    /// <returns><c>true</c> when the move is allowed.</returns>
    public bool CanTraverse(int fromX, int fromY, int toX, int toY, uint terrainMask) =>
        this.CanTraverse(
            fromX, fromY, _ground.PeekTile(fromX, fromY), toX, toY, _ground.PeekTile(toX, toY), terrainMask);

    /// <summary>
    /// Gets what <see cref="CanTraverse(int, int, int, int, uint)"/> does, for one who has read both tiles already: a body
    /// asks this of every tile it touches, each tick.
    /// </summary>
    internal bool CanTraverse(int fromX, int fromY, in MapTile from, int toX, int toY, in MapTile to, uint terrainMask)
    {
        // Target tile must be walkable
        if (!this.IsOpen(toX, toY, in to, terrainMask))
        {
            return false;
        }

        // Check diagonal movement: prevent cutting through corners between two impassable tiles
        int dx = toX - fromX;
        int dy = toY - fromY;

        if (dx != 0 && dy != 0)
        {
            // Moving diagonally: check adjacent orthogonals
            bool adj1Walkable = this.IsOpen(fromX + dx, fromY, terrainMask);
            bool adj2Walkable = this.IsOpen(fromX, fromY + dy, terrainMask);

            if (!adj1Walkable && !adj2Walkable)
            {
                // Both adjacent cardinal tiles are impassable (corner cutting squeeze)
                return false;
            }
        }

        // Check height level transition and vertical cliff barriers
        byte fromHeight = from.HeightLevel;
        byte toHeight = to.HeightLevel;

        if (fromHeight != toHeight && !this.CrossesADeck(fromX, fromY, toX, toY, terrainMask))
        {
            if (Math.Abs(fromHeight - toHeight) <= 1 && TerrainMask.IsJumping(terrainMask))
            {
                if (dx != 0 && dy != 0)
                {
                    byte h1 = this.GetHeightLevel(fromX + dx, fromY);
                    byte h2 = this.GetHeightLevel(fromX, fromY + dy);
                    bool side1Clear = Math.Abs(h1 - fromHeight) <= 1 && Math.Abs(h1 - toHeight) <= 1;
                    bool side2Clear = Math.Abs(h2 - fromHeight) <= 1 && Math.Abs(h2 - toHeight) <= 1;
                    return side1Clear || side2Clear;
                }

                return true;
            }

            return false;
        }

        return true;
    }

    // A water creature swims beneath a deck.
    private bool CrossesADeck(int fromX, int fromY, int toX, int toY, uint terrainMask) =>
        !TerrainMask.IsWaterBound(terrainMask) && DeckRule.CrossesADeck(_decks, fromX, fromY, toX, toY);

    /// <summary>
    /// Gets whether a collider with <paramref name="terrainMask"/> may stand on a tile: walkable ground, deep water for
    /// a swimmer, one of its own depth tiers for a water creature, or lava for whom it does not stop
    /// (<see cref="TerrainMask.EntersLava"/>). Water and lava are all that any of them passes; props and structures in or beside it still stop them.
    /// </summary>
    /// <param name="x">World tile X.</param>
    /// <param name="y">World tile Y.</param>
    /// <param name="terrainMask">The mover's collision mask.</param>
    /// <returns><c>true</c> when the tile is open.</returns>
    public bool IsOpen(int x, int y, uint terrainMask) => this.IsOpen(x, y, _ground.PeekTile(x, y), terrainMask);

    /// <summary>Gets what <see cref="IsOpen(int, int, uint)"/> does, for one who has read the tile already.</summary>
    internal bool IsOpen(int x, int y, in MapTile tile, uint terrainMask)
    {
        bool waterBound = TerrainMask.IsWaterBound(terrainMask);
        if (!waterBound && this.GetWalkability(x, y, in tile) != TileWalkability.Impassable)
        {
            return true;
        }

        bool groundOpen = waterBound
            ? TerrainMask.AllowsWaterTier(terrainMask, (int)WaterDepth.TierOf(tile))
            : (TerrainMask.CanSwim(terrainMask) && WaterWading.IsWater(tile.Biome)) ||
                (TerrainMask.EntersLava(terrainMask) && BiomeLand.IsLava(in tile));
        return groundOpen &&
            !_props.HasSolidPropAt(x, y) &&
            !_pieces.TryGet(x, y, out _);
    }

    /// <summary>The grid filtered to a specific collider mask (water tiers and/or jump traversal).</summary>
    private sealed class MaskedGrid(TileWalkabilityGrid grid, uint terrainMask) : ITileWalkabilityGrid
    {
        public TileWalkability GetWalkability(int worldTileX, int worldTileY) =>
            grid.IsOpen(worldTileX, worldTileY, terrainMask) ? TileWalkability.WalkableNormal : TileWalkability.Impassable;

        public float GetMoveCost(int worldTileX, int worldTileY) =>
            this.IsWalkable(worldTileX, worldTileY) ? 1f : float.PositiveInfinity;

        public bool IsWalkable(int worldTileX, int worldTileY) =>
            grid.IsOpen(worldTileX, worldTileY, terrainMask);

        public bool IsClearToStandOn(int worldTileX, int worldTileY) =>
            this.IsWalkable(worldTileX, worldTileY) && grid.LeavesRoomToStand(worldTileX, worldTileY);

        public byte GetHeightLevel(int worldTileX, int worldTileY) => grid.GetHeightLevel(worldTileX, worldTileY);

        public byte GetSurfaceHeightLevel(float worldX, float worldY, float tileSize) =>
            grid.GetSurfaceHeightLevel(worldX, worldY, tileSize);

        public bool CanTraverse(int fromX, int fromY, int toX, int toY) =>
            grid.CanTraverse(fromX, fromY, toX, toY, terrainMask);

        public ITileWalkabilityGrid ForTerrainMask(uint mask) => grid.ForTerrainMask(mask);

        public bool IsLavaAt(Vector2 position) => grid.IsLavaAt(position);
    }
}

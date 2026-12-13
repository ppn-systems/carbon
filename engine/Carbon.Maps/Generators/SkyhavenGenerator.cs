// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Caverns;
using Carbon.Maps.Data;
using Carbon.Maps.Landmarks;
using Carbon.Maps.Props;
using Carbon.Maps.Worlds;

namespace Carbon.Maps.Generators;

/// <summary>
/// Deterministic generator for Skyhaven (Vân Thành), backed by the hand-crafted
/// <c>resources/maps/skyhaven.json</c> tilemap (ADR-050).
/// </summary>
public sealed class SkyhavenGenerator : IWorldGenerator
{
    private static readonly Lazy<StructureCatalog> s_shippedStructures = new(StructureCatalog.LoadEmbedded);

    private readonly HandCraftedMapTemplate _map;

    /// <summary>Tile X of the South Airship Balloon dock in Skyhaven.</summary>
    public static int BalloonDockTileX => HandCraftedMapCatalog.Skyhaven.BalloonDockTile.X;

    /// <summary>Tile Y of the South Airship Balloon dock in Skyhaven.</summary>
    public static int BalloonDockTileY => HandCraftedMapCatalog.Skyhaven.BalloonDockTile.Y;

    /// <inheritdoc/>
    public ulong Seed { get; }

    /// <inheritdoc/>
    public WorldGenerationConfig Settings { get; }

    /// <inheritdoc/>
    public StructureCatalog Structures { get; }

    /// <inheritdoc/>
    public PointOfInterestResolver? Landmarks => null;

    /// <inheritdoc/>
    public CaveEntranceResolver? Caves => null;

    /// <inheritdoc/>
    public StructureKind CavePortalKind => StructureKind.None;

    /// <inheritdoc/>
    public (int X, int Y) SpawnTile => _map.SpawnTile;

    /// <summary>Initializes a new instance of <see cref="SkyhavenGenerator"/>.</summary>
    public SkyhavenGenerator(ulong seed = 50501UL, float frequency = 0.02f, float tileSize = 32f, StructureCatalog? structures = null)
        : this(HandCraftedMapCatalog.Skyhaven, seed, frequency, tileSize, structures)
    {
    }

    /// <summary>Initializes a new instance of <see cref="SkyhavenGenerator"/> from a specific hand-crafted template.</summary>
    public SkyhavenGenerator(
        HandCraftedMapTemplate map,
        ulong seed = 50501UL,
        float frequency = 0.02f,
        float tileSize = 32f,
        StructureCatalog? structures = null)
    {
        _map = map ?? throw new ArgumentNullException(nameof(map));
        this.Seed = seed;
        this.Settings = new WorldGenerationConfig(seed, frequency, tileSize);
        this.Structures = structures ?? s_shippedStructures.Value;
    }

    /// <inheritdoc/>
    public Chunk2D GenerateChunk(int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        Chunk2D chunk = new(chunkX, chunkY);
        this.PopulateChunk(chunk, chunkX, chunkY, frequency, tileSize);
        return chunk;
    }

    /// <inheritdoc/>
    public void PopulateChunk(Chunk2D chunk, int chunkX, int chunkY, float? frequency = null, float? tileSize = null)
    {
        ArgumentNullException.ThrowIfNull(chunk, nameof(chunk));
        chunk.Reset(chunkX, chunkY);

        float tileSizePx = tileSize ?? this.Settings.TileSize;
        int startX = chunkX * Chunk2D.Size;
        int startY = chunkY * Chunk2D.Size;

        for (int localY = 0; localY < Chunk2D.Size; localY++)
        {
            int wy = startY + localY;
            for (int localX = 0; localX < Chunk2D.Size; localX++)
            {
                chunk.SetTile(localX, localY, _map.SampleTile(startX + localX, wy));
            }
        }

        ReadOnlySpan<HandCraftedPropPlacement> chunkProps = _map.GetPropsInChunk(chunkX, chunkY);
        for (int i = 0; i < chunkProps.Length; i++)
        {
            HandCraftedPropPlacement p = chunkProps[i];
            int lx = Chunk2D.ToLocalCoord(p.TileX);
            int ly = Chunk2D.ToLocalCoord(p.TileY);
            chunk.AddProp(CreateProp(p.Type, p.Scale, lx, ly, p.TileX, p.TileY, tileSizePx));
        }
    }

    /// <inheritdoc/>
    public void PrewarmHydrology(int worldTileX, int worldTileY, int radiusTiles, ulong stream = 0)
    {
    }

    /// <inheritdoc/>
    public void ReleaseStream(ulong stream)
    {
    }

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY) => _map.SampleTile(worldX, worldY);

    /// <inheritdoc/>
    public MapTile SampleTile(int worldX, int worldY, float? frequency = null) => _map.SampleTile(worldX, worldY);

    private static readonly PropDestructibility s_indestructibleFlora = new(false, 120f, 120f, 99, false);
    private static readonly PropDestructibility s_indestructibleMineral = new(false, 200f, 200f, 99, false);
    private static readonly PropDestructibility s_decorativeFlora = new(false, 20f, 20f, 0, false);

    private static bool TryGetPropSpec(
        MapPropKind type,
        out (PropCategory Category, PropDestructibility Destructibility, float VisualRadius, float CollisionRadius, float CanopyHeight, float CanopyOffsetY, bool HasCanopy, uint PrimaryColor, uint SecondaryColor) spec)
    {
        if (type == MapPropKind.CherryBlossomTree)
        {
            spec = (PropCategory.Flora, s_indestructibleFlora, 32f, 7.5f, 34f, -20f, true, 0xF472B6FFu, 0x5B3A29FFu);
            return true;
        }

        if (type == MapPropKind.OakTree)
        {
            spec = (PropCategory.Flora, s_indestructibleFlora, 32f, 7.5f, 34f, -20f, true, 0x166534FFu, 0x78350FFFu);
            return true;
        }

        if (type == MapPropKind.PineTree)
        {
            spec = (PropCategory.Flora, s_indestructibleFlora, 30f, 7.0f, 30f, -18f, true, 0x14532DFFu, 0x5B3A29FFu);
            return true;
        }

        if (type == MapPropKind.BirchTree)
        {
            spec = (PropCategory.Flora, s_indestructibleFlora, 30f, 7.0f, 32f, -19f, true, 0x84CC16FFu, 0xF8FAFCFFu);
            return true;
        }

        if (type == MapPropKind.WillowTree)
        {
            spec = (PropCategory.Flora, s_indestructibleFlora, 38f, 8.0f, 36f, -20f, true, 0x4D7C0FFFu, 0x3F6212FFu);
            return true;
        }

        if (type == MapPropKind.Boulder)
        {
            spec = (PropCategory.Mineral, s_indestructibleMineral, 18f, 12f, 0f, 0f, true, 0x94A3B8FFu, 0x475569FFu);
            return true;
        }

        if (type == MapPropKind.AncientShrine)
        {
            spec = (PropCategory.Structure, s_indestructibleMineral, 32f, 14f, 0f, 0f, false, 0x818CF8FFu, 0x4338CAFFu);
            return true;
        }

        if (type == MapPropKind.CrystalCluster)
        {
            spec = (PropCategory.Mineral, s_indestructibleMineral, 22f, 10f, 0f, 0f, false, 0x38BDF8FFu, 0x0EA5E9FFu);
            return true;
        }

        if (type == MapPropKind.GlacialCrystal)
        {
            spec = (PropCategory.Mineral, s_indestructibleMineral, 22f, 10f, 0f, 0f, false, 0xE0F2FEFFu, 0x0EA5E9FFu);
            return true;
        }

        if (type == MapPropKind.LooseStones)
        {
            spec = (PropCategory.Mineral, s_decorativeFlora, 12f, 0f, 0f, 0f, false, 0xCBD5E1FFu, 0x94A3B8FFu);
            return true;
        }

        spec = default;
        return false;
    }

    private static MapProp CreateProp(
        MapPropKind type,
        float scale,
        int localX,
        int localY,
        int worldX,
        int worldY,
        float tileSizePx)
    {
        float cx = (worldX + 0.5f) * tileSizePx;
        float cy = (worldY + 0.5f) * tileSizePx;
        if (TryGetPropSpec(type, out (PropCategory Category, PropDestructibility Destructibility, float VisualRadius, float CollisionRadius, float CanopyHeight, float CanopyOffsetY, bool HasCanopy, uint PrimaryColor, uint SecondaryColor) spec))
        {
            return new MapProp(
                type,
                spec.Category,
                spec.Destructibility,
                localX,
                localY,
                cx,
                cy,
                spec.VisualRadius * scale,
                spec.CollisionRadius * scale,
                spec.CanopyHeight * scale,
                spec.CanopyOffsetY * scale,
                spec.HasCanopy,
                spec.PrimaryColor,
                spec.SecondaryColor,
                scale);
        }

        return new MapProp(type, PropCategory.Flora, s_decorativeFlora, localX, localY, cx, cy, 10f * scale, 0f, 0f, 0f, false, 0xF472B6FFu, 0xFDE047FFu, scale);
    }
}

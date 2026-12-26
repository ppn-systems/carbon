// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Data;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>The aids of building: the ghost of the piece or the highlight of the aimed tile, and the building sites.</summary>
internal sealed class AimPass(LoadedArt art)
{
    private readonly PlacementGhostRenderer _ghost = new();
    private readonly ConstructionSiteRenderer _sites = new();

    public void Draw(in WorldFrame frame, GeometryBatch batch, in PlacementPreview aim, BuildPaletteState? palette)
    {
        _ghost.BeginFrame();
        _sites.BeginFrame(frame.World);
        if (aim.HasTile && !_ghost.TryDraw(batch, frame.World, art.Library, frame.TileSize, aim.TileX, aim.TileY, palette))
        {
            Highlight(batch, frame.World, frame.Chunks, aim.TileX, aim.TileY);
        }
    }

    public void DrawSites(in WorldFrame frame, GeometryBatch batch, RoofCover? cover) =>
        _sites.DrawMarkers(batch, art.Library, frame.TileSize, frame.View, frame.Time, cover);

    /// <summary>Draws the bars of the sites on the screen, under their labels.</summary>
    public void DrawBars(in WorldFrame frame, GeometryBatch batch, OverlayScale scale) =>
        _sites.DrawBars(batch, frame.Camera, scale, frame.TileSize);

    public void DrawText(in WorldFrame frame, SpriteBatch sprites, BitmapFont font, OverlayScale scale)
    {
        _ghost.DrawText(sprites, font, scale, frame.Camera, frame.TileSize);
        _sites.DrawText(sprites, font, scale, frame.Camera, frame.Hero, frame.TileSize);
    }

    private static void Highlight(GeometryBatch batch, IWorldInventoryView world, ChunkWorld2D chunks, int tileX, int tileY)
    {
        float tileSize = chunks.TileSize;
        float x = tileX * tileSize;
        float y = tileY * tileSize;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        ItemSlot active = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
        bool isPlaceable = active.Quantity > 0 &&
            world.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? archetype) &&
            archetype is { Category: ItemCategory.Placeable };

        if (isPlaceable)
        {
            MapTile tile = chunks.Chunks.LoadTile(tileX, tileY);
            bool occupied = chunks.Props.HasSolidPropAt(tileX, tileY) ||
                chunks.Props.HasGrowingTreeAt(tileX, tileY) ||
                chunks.Buildings.TryGetStructure(tileX, tileY, out _) ||
                WaterWading.IsWater(tile.Biome) ||
                tile.IsSolid;
            ColorRgba tint = occupied ? new ColorRgba(239, 68, 68, 120) : new ColorRgba(34, 197, 94, 110);
            ColorRgba border = occupied ? new ColorRgba(248, 113, 113, 225) : new ColorRgba(74, 222, 128, 225);
            batch.FillRectangle(new RectangleF(x + 2f, y + 2f, tileSize - 4f, tileSize - 4f), tint);
            batch.DrawRectangle(new RectangleF(x + 1f, y + 1f, tileSize - 2f, tileSize - 2f), border, 1.5f);
            return;
        }

        if (chunks.Props.TryPeekPropAt(tileX, tileY, out Maps.Props.MapProp aimed) &&
            !aimed.Destructibility.IsDestroyed &&
            aimed.Destructibility.IsDestructible)
        {
            batch.DrawRectangle(new RectangleF(x + 2f, y + 2f, tileSize - 4f, tileSize - 4f), new ColorRgba(250, 204, 21, 195), 1.6f);
        }
    }
}

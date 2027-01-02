// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.World.Construction;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.Rendering.World.Structures;
using Carbon.App.Rendering.World.Terrain.Roofs.Geometry;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Maps.Building;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>The aids of building: the ghost of the piece or the highlight of the aimed tile, and the building sites.</summary>
internal sealed class AimPass(LoadedArt art)
{
    private readonly PlacementGhostRenderer _ghost = new();
    private readonly ConstructionSiteRenderer _sites = new();

    public void Draw(
        in WorldFrame frame,
        GeometryBatch batch,
        in PlacementPreview aim,
        BuildPaletteState? palette,
        IWorldInventoryView inventory,
        IWorldConstructionView construction)
    {
        _ghost.BeginFrame();
        _sites.BeginFrame(construction);
        // Neither a ghost nor an outline tells what is behind a standing cracked wall (ADR-228 D11).
        if (aim.HasTile && !HiddenChambers.Hides(frame.Chunks, aim.TileX, aim.TileY) && !_ghost.TryDraw(batch, inventory, construction, frame.Chunks, art.Library, (aim.TileX, aim.TileY), palette))
        {
            Highlight(batch, inventory, frame.Chunks, aim.TileX, aim.TileY);
        }
    }

    public void DrawSites(in WorldFrame frame, GeometryBatch batch, RoofCover? cover) =>
        _sites.DrawMarkers(batch, art.Library, frame.TileSize, frame.View, frame.Time, cover, frame.Chunks);

    /// <summary>Draws the bars of the sites on the screen, under their labels.</summary>
    public void DrawBars(in WorldFrame frame, GeometryBatch batch, OverlayScale scale) =>
        _sites.DrawBars(batch, frame.Camera, scale, frame.TileSize);

    public void DrawText(in WorldFrame frame, SpriteBatch sprites, BitmapFont font, OverlayScale scale)
    {
        _ghost.DrawText(sprites, font, scale, frame.Camera, frame.TileSize);
        _sites.DrawText(sprites, font, scale, frame.Camera, frame.Hero, frame.TileSize);
    }

    private static void Highlight(GeometryBatch batch, IWorldInventoryView inventory, ChunkWorld2D chunks, int tileX, int tileY)
    {
        float tileSize = chunks.TileSize;
        float x = tileX * tileSize;
        float y = tileY * tileSize;
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        ItemSlot active = inventory.SelectedHotbarSlot < slots.Length ? slots[inventory.SelectedHotbarSlot] : ItemSlot.Empty;
        // A sapling is the one thing put down from the hand that is no structure.
        bool isSapling = active.Quantity > 0 &&
            inventory.Items.Rules.Items.TryGet(active.ItemId, out ItemArchetype? archetype) &&
            archetype is { Category: ItemCategory.Placeable, PlaceableStructureType: (byte)StructureKind.None };

        if (isSapling)
        {
            bool refused = chunks.PropEdits.Trees.Judge(tileX, tileY) != PlantOutcome.Planted;
            ColorRgba tint = refused ? new ColorRgba(239, 68, 68, 120) : new ColorRgba(34, 197, 94, 110);
            ColorRgba border = refused ? new ColorRgba(248, 113, 113, 225) : new ColorRgba(74, 222, 128, 225);
            batch.FillRectangle(new RectangleF(x + 2f, y + 2f, tileSize - 4f, tileSize - 4f), tint);
            batch.DrawRectangle(new RectangleF(x + 1f, y + 1f, tileSize - 2f, tileSize - 2f), border, 1.5f);
            return;
        }

        if (chunks.Props.TryPeekPropAt(tileX, tileY, out Maps.Data.MapProp aimed) &&
            !aimed.Destructibility.IsDestroyed &&
            aimed.Destructibility.IsDestructible)
        {
            batch.DrawRectangle(new RectangleF(x + 2f, y + 2f, tileSize - 4f, tileSize - 4f), new ColorRgba(250, 204, 21, 195), 1.6f);
        }
    }
}

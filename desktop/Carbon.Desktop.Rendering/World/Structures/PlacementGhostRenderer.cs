// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Structures.Bakers;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Draws the ghost of the structure a player is about to place: its art, green when the server rules accept it, red with
/// the reason otherwise. Render-only: every mutation is decided by the server.
/// </summary>
internal sealed class PlacementGhostRenderer
{
    private static readonly ColorRgba s_validFill = new(34, 197, 94, 70);
    private static readonly ColorRgba s_validBorder = new(74, 222, 128, 235);
    private static readonly ColorRgba s_invalidFill = new(239, 68, 68, 90);
    private static readonly ColorRgba s_invalidBorder = new(248, 113, 113, 235);
    private static readonly ColorRgba s_interactionCell = new(250, 204, 21, 220);
    private static readonly ColorRgba s_interactionFill = new(250, 204, 21, 55);
    private static readonly ColorRgba s_roofSupportRing = new(56, 189, 248, 200);

    private readonly CachedText _ghostLabel = new();
    private readonly List<(int X, int Y)> _dragTiles = new(32);

    private bool _hasGhost;
    private int _ghostX;
    private int _ghostY;
    private int _ghostWidth;
    private int _batchCount = 1;
    private int _batchHave;
    private int _batchNeed;
    private StructureKind _ghostType;
    private BuildOutcomeCode _ghostCode;

    /// <summary>Forgets the ghost of the last frame.</summary>
    public void BeginFrame()
    {
        _hasGhost = false;
        _batchCount = 1;
        _batchHave = 0;
        _batchNeed = 0;
    }

    /// <summary>
    /// Draws the placement ghost when a placeable kit is selected on the hotbar or in the Architect Build Palette.
    /// </summary>
    /// <returns><c>true</c> when a ghost was drawn (the caller then skips the plain tile highlight).</returns>
    public bool TryDraw(
        GeometryBatch batch,
        IWorldInventoryView inventory,
        IWorldConstructionView construction,
        ChunkWorld2D chunks,
        IVectorArtLibrary? art,
        (int X, int Y) tile,
        BuildPaletteState? palette = null)
    {
        if (!BlueprintInHand.TryResolve(inventory, palette, out StructureKind type))
        {
            return false;
        }

        float tileSize = chunks.TileSize;
        _dragTiles.Clear();
        if (palette is { IsDragging: true, ToolMode: BuildToolMode.Place } && palette.SelectedStructure == type)
        {
            BuildDragPlanner.CollectTiles(palette.DrawMode, palette.DragStartTileX, palette.DragStartTileY, tile.X, tile.Y, _dragTiles);
        }
        else
        {
            _dragTiles.Add(tile);
        }

        StructureCatalog? catalog = construction.StructureDefinitions;
        StructureDefinition? definition = catalog is not null && catalog.TryGet(type, out StructureDefinition def) ? def : null;
        StructureRotation rotation = palette?.RotationFor(catalog, type) ?? StructureRotation.North;

        BuildOutcomeCode primaryCode = BuildOutcomeCode.Ok;
        for (int i = 0; i < _dragTiles.Count; i++)
        {
            (int tx, int ty) = _dragTiles[i];
            BuildOutcomeCode code = construction.PreviewPlacement(tx, ty, type, rotation, out int width, out int height);
            if (i == _dragTiles.Count - 1)
            {
                primaryCode = code;
                _ghostX = tx;
                _ghostY = ty;
                _ghostWidth = width;
            }

            bool valid = code == BuildOutcomeCode.Ok;
            RectangleF area = new(tx * tileSize, ty * tileSize, width * tileSize, height * tileSize);

            // A floor under what stands is shown by its rim, so the piece stays in front of it.
            if (valid && FloorSitesUnderPieces.Covers(chunks, tx, ty, type))
            {
                batch.DrawRectangle(FootprintArt.Inset(area, 1f), s_validBorder, 3f);
                continue;
            }

            byte previewAlpha = valid ? (byte)130 : (byte)90;
            if (type is StructureKind.WoodDoor or StructureKind.StoneDoor or StructureKind.MetalDoor)
            {
                DoorBaker.DrawDoorPreview(batch, chunks, type, tx, ty, rotation, tileSize, isOpen: false, previewAlpha);
            }
            else
            {
                FootprintArt.Draw(batch, art, type, rotation, definition?.Category ?? StructureCategory.None, tx, ty, tileSize, previewAlpha);
            }

            batch.FillRectangle(FootprintArt.Inset(area, 2f), valid ? s_validFill : s_invalidFill);
            batch.DrawRectangle(FootprintArt.Inset(area, 1f), valid ? s_validBorder : s_invalidBorder, 1.6f);
            if (!valid)
            {
                batch.DrawLine(new Vector2(area.X + 5f, area.Y + 5f), new Vector2(area.X + area.Width - 5f, area.Y + area.Height - 5f), s_invalidBorder, 1.6f);
                batch.DrawLine(new Vector2(area.X + area.Width - 5f, area.Y + 5f), new Vector2(area.X + 5f, area.Y + area.Height - 5f), s_invalidBorder, 1.6f);
            }
        }

        if (definition is not null && _dragTiles.Count == 1)
        {
            if (definition.HasInteractionCell)
            {
                (int ix, int iy) = definition.GetRotatedInteractionCell(tile.X, tile.Y, rotation);
                RectangleF spot = FootprintArt.Inset(new RectangleF(ix * tileSize, iy * tileSize, tileSize, tileSize), 4f);
                batch.FillRectangle(spot, s_interactionFill);
                batch.DrawRectangle(spot, s_interactionCell, 1.4f);
            }

            if (definition.SupportOverlayRadius > 0)
            {
                int r = definition.SupportOverlayRadius;
                RectangleF roofSpan = new((tile.X - r) * tileSize, (tile.Y - r) * tileSize, ((r * 2) + 1) * tileSize, ((r * 2) + 1) * tileSize);
                FootprintArt.DrawDashedRectangle(batch, roofSpan, s_roofSupportRing, 1.4f, dash: 7f, gap: 5f);
            }
        }

        _hasGhost = true;
        _batchCount = _dragTiles.Count;
        _ghostType = type;
        _ghostCode = primaryCode;

        if (_batchCount > 1 && definition is not null && definition.Cost.Count > 0)
        {
            MaterialCost first = definition.Cost[0];
            _batchNeed = first.Quantity * _batchCount;
            _batchHave = BlueprintInHand.CountInBag(inventory, first.ItemId);
        }

        return true;
    }

    /// <summary>Draws why the ghost is refused, or what it places, above it (screen space).</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, OverlayScale scale, CameraRig2D cameraRig, float tileSize)
    {
        if (_hasGhost)
        {
            string label = _batchCount > 1
                ? _ghostLabel.Format(
                    "build.batch_preview",
                    new TextArg("name", GameText.StructureName(_ghostType)),
                    new TextArg("count", _batchCount),
                    new TextArg("have", _batchHave),
                    new TextArg("need", _batchNeed))
                : (_ghostCode == BuildOutcomeCode.Ok
                    ? _ghostLabel.Format("build.place_blueprint", new TextArg("name", GameText.StructureName(_ghostType)))
                    : BuildOutcomeText.DescribeFor(_ghostCode, _ghostType));
            ColorRgba color = _ghostCode == BuildOutcomeCode.Ok ? new ColorRgba(134, 239, 172, 255) : new ColorRgba(252, 165, 165, 255);
            Vector2 top = new((_ghostX + (_ghostWidth * 0.5f)) * tileSize, _ghostY * tileSize);
            FootprintArt.DrawCenteredLabel(spriteBatch, font, scale, cameraRig.Camera.WorldToScreen(in top), label, color, offsetY: 16f);
        }
    }
}

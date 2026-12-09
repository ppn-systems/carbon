// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Draws the client-side building UX on top of the world: the placement ghost (structure <c>.cvg.json</c> art, green
/// when the server rules accept it, red with the reason otherwise), blueprint and frame sites with construction
/// progress, and deconstruction progress. Render-only: every mutation is decided by the server.
/// </summary>
internal sealed class ConstructionOverlayRenderer
{
    private const float LabelRadiusPx = 260f;

    private static readonly ColorRgba s_validFill = new(34, 197, 94, 70);
    private static readonly ColorRgba s_validBorder = new(74, 222, 128, 235);
    private static readonly ColorRgba s_invalidFill = new(239, 68, 68, 90);
    private static readonly ColorRgba s_invalidBorder = new(248, 113, 113, 235);
    private static readonly ColorRgba s_blueprintFill = new(59, 130, 246, 40);
    private static readonly ColorRgba s_blueprintBorder = new(96, 165, 250, 220);
    private static readonly ColorRgba s_frameBorder = new(217, 160, 82, 230);
    private static readonly ColorRgba s_scaffold = new(180, 130, 70, 170);
    private static readonly ColorRgba s_barBack = new(15, 23, 42, 210);
    private static readonly ColorRgba s_buildBar = new(34, 197, 94, 255);
    private static readonly ColorRgba s_deconstructBar = new(249, 115, 22, 255);
    private static readonly ColorRgba s_textOutline = new(10, 12, 18, 255);
    private readonly CachedText _ghostLabel = new();
    private static readonly ColorRgba s_interactionCell = new(250, 204, 21, 220);
    private static readonly ColorRgba s_interactionFill = new(250, 204, 21, 55);
    private static readonly ColorRgba s_roofSupportRing = new(56, 189, 248, 200);

    private readonly List<ConstructionMarker> _markers = new(32);
    private readonly List<(int X, int Y)> _dragTiles = new(32);

    private bool _hasGhost;
    private int _ghostX;
    private int _ghostY;
    private int _ghostWidth;
    private int _ghostHeight;
    private int _batchCount = 1;
    private int _batchHave;
    private int _batchNeed;
    private StructureKind _ghostType;
    private BuildOutcomeCode _ghostCode;

    /// <summary>Snapshots the markers known to the client for this frame.</summary>
    public void BeginFrame(IWorldConstructionView world)
    {
        world.CopyConstructionMarkers(_markers);
        _hasGhost = false;
        _batchCount = 1;
        _batchHave = 0;
        _batchNeed = 0;
    }

    /// <summary>
    /// Draws the placement ghost when a placeable kit is selected on the hotbar or in the Architect Build Palette.
    /// </summary>
    /// <returns><c>true</c> when a ghost was drawn (the caller then skips the plain tile highlight).</returns>
    public bool TryDrawPlacementGhost(
        GeometryBatch batch,
        IWorldReadModel world,
        IVectorArtLibrary? art,
        float tileSize,
        int tileX,
        int tileY,
        BuildPaletteState? palette = null)
    {
        StructureRotation rotation = palette?.Rotation ?? StructureRotation.North;
        if (!TryResolveActiveBlueprint(world, palette, out StructureKind type))
        {
            return false;
        }

        _dragTiles.Clear();
        if (palette is { IsDragging: true, ToolMode: BuildToolMode.Place } && palette.SelectedStructure == type)
        {
            BuildDragPlanner.CollectTiles(palette.DrawMode, palette.DragStartTileX, palette.DragStartTileY, tileX, tileY, _dragTiles);
        }
        else
        {
            _dragTiles.Add((tileX, tileY));
        }

        StructureCatalog? catalog = world.StructureDefinitions;
        StructureDefinition? definition = catalog is not null && catalog.TryGet(type, out StructureDefinition def) ? def : null;
        if (definition is not null && !definition.Rotatable)
        {
            rotation = StructureRotation.North;
        }

        BuildOutcomeCode primaryCode = BuildOutcomeCode.Ok;
        for (int i = 0; i < _dragTiles.Count; i++)
        {
            (int tx, int ty) = _dragTiles[i];
            BuildOutcomeCode code = world.PreviewPlacement(tx, ty, type, rotation, out int width, out int height);
            if (i == _dragTiles.Count - 1)
            {
                primaryCode = code;
                _ghostX = tx;
                _ghostY = ty;
                _ghostWidth = width;
                _ghostHeight = height;
            }

            bool valid = code == BuildOutcomeCode.Ok;
            byte previewAlpha = valid ? (byte)130 : (byte)90;
            if (type is StructureKind.WoodDoor or StructureKind.StoneDoor or StructureKind.MetalDoor &&
                world.ChunkWorld is { } chunkWorld)
            {
                SmartStructureBaker.DrawDoorPreview(batch, chunkWorld, type, tx, ty, rotation, tileSize, isOpen: false, previewAlpha);
            }
            else
            {
                DrawFootprintArt(batch, art, type, tx, ty, width, height, tileSize, previewAlpha);
            }

            RectangleF area = new(tx * tileSize, ty * tileSize, width * tileSize, height * tileSize);
            batch.FillRectangle(Inset(area, 2f), valid ? s_validFill : s_invalidFill);
            batch.DrawRectangle(Inset(area, 1f), valid ? s_validBorder : s_invalidBorder, 1.6f);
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
                (int ix, int iy) = definition.GetRotatedInteractionCell(tileX, tileY, rotation);
                RectangleF spot = Inset(new RectangleF(ix * tileSize, iy * tileSize, tileSize, tileSize), 4f);
                batch.FillRectangle(spot, s_interactionFill);
                batch.DrawRectangle(spot, s_interactionCell, 1.4f);
            }

            if (definition.SupportOverlayRadius > 0)
            {
                int r = definition.SupportOverlayRadius;
                RectangleF roofSpan = new((tileX - r) * tileSize, (tileY - r) * tileSize, ((r * 2) + 1) * tileSize, ((r * 2) + 1) * tileSize);
                DrawDashedRectangle(batch, roofSpan, s_roofSupportRing, 1.4f, dash: 7f, gap: 5f);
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
            _batchHave = CountBagItem(world, first.ItemId);
        }

        return true;
    }

    /// <summary>Draws blueprint / frame sites and deconstruction bars inside the visible world rectangle.</summary>
    public void DrawMarkers(GeometryBatch batch, IVectorArtLibrary? art, float tileSize, float minX, float minY, float maxX, float maxY, float animTime)
    {
        for (int i = 0; i < _markers.Count; i++)
        {
            ConstructionMarker m = _markers[i];
            RectangleF area = new(m.AnchorX * tileSize, m.AnchorY * tileSize, m.Width * tileSize, m.Height * tileSize);
            if (area.X > maxX || area.Y > maxY || area.X + area.Width < minX || area.Y + area.Height < minY)
            {
                continue;
            }

            if (m.IsDeconstruction)
            {
                byte pulse = (byte)(150 + (int)(80f * (0.5f + (0.5f * MathF.Sin(animTime * 6f)))));
                batch.DrawRectangle(Inset(area, 1f), new ColorRgba(249, 115, 22, pulse), 1.6f);
                DrawProgressBar(batch, area, m.Progress, s_deconstructBar);
                continue;
            }

            if (m.Stage == ConstructionStage.Frame)
            {
                DrawFootprintArt(batch, art, m.Type, m.AnchorX, m.AnchorY, m.Width, m.Height, tileSize, (byte)(70 + (int)(150f * m.Progress)));
                DrawScaffold(batch, area);
                batch.DrawRectangle(Inset(area, 1f), s_frameBorder, 1.4f);
            }
            else
            {
                DrawFootprintArt(batch, art, m.Type, m.AnchorX, m.AnchorY, m.Width, m.Height, tileSize, 70);
                batch.FillRectangle(Inset(area, 2f), s_blueprintFill);
                DrawDashedRectangle(batch, Inset(area, 1f), s_blueprintBorder, 1.4f, dash: 5f, gap: 3f);
            }

            DrawProgressBar(batch, area, m.Progress, s_buildBar);
        }
    }

    /// <summary>Draws the ghost reason label and site / deconstruction labels near the player (screen space).</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, CameraRig2D cameraRig, Vector2 playerPos, float tileSize)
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
                    : BuildOutcomeText.Describe(_ghostCode));
            ColorRgba color = _ghostCode == BuildOutcomeCode.Ok ? new ColorRgba(134, 239, 172, 255) : new ColorRgba(252, 165, 165, 255);
            Vector2 top = new((_ghostX + (_ghostWidth * 0.5f)) * tileSize, _ghostY * tileSize);
            DrawCenteredLabel(spriteBatch, font, cameraRig, top, label, color, offsetY: 16f);
        }

        Span<char> labelBuf = stackalloc char[64];
        float radiusSq = LabelRadiusPx * LabelRadiusPx;
        for (int i = 0; i < _markers.Count; i++)
        {
            ConstructionMarker m = _markers[i];
            Vector2 top = new((m.AnchorX + (m.Width * 0.5f)) * tileSize, m.AnchorY * tileSize);
            if (Vector2.DistanceSquared(top, playerPos) > radiusSq)
            {
                continue;
            }

            int percent = (int)MathF.Round(m.Progress * 100f);
            ReadOnlySpan<char> label = m.IsDeconstruction
                ? FormatPercentLabel("build.deconstructing", percent, labelBuf)
                : m.Stage == ConstructionStage.Frame
                    ? FormatPercentLabel("build.progress", percent, labelBuf)
                    : GameText.Get("build.needs_materials");
            ColorRgba color = m.IsDeconstruction ? new ColorRgba(253, 186, 116, 255) : new ColorRgba(191, 219, 254, 255);
            DrawCenteredLabel(spriteBatch, font, cameraRig, top, label, color, offsetY: 22f);
        }
    }

    private static bool TryResolveActiveBlueprint(IWorldInventoryView world, BuildPaletteState? palette, out StructureKind type)
    {
        if (palette is { ToolMode: BuildToolMode.Place, SelectedStructure: not StructureKind.None })
        {
            type = palette.SelectedStructure;
            return true;
        }

        return TryGetHeldBlueprint(world, out type);
    }

    private static int CountBagItem(IWorldInventoryView world, string itemCode)
    {
        if (!world.Items.Rules.ItemCatalog.TryGetByCode(itemCode, out ItemCatalogEntry? entry))
        {
            return 0;
        }

        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return PlayerInventoryLayout.CountItem(slots, entry.Id);
    }

    private static bool TryGetHeldBlueprint(IWorldInventoryView world, out StructureKind type)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        ItemSlot held = world.SelectedHotbarSlot < slots.Length ? slots[world.SelectedHotbarSlot] : ItemSlot.Empty;
        if (!held.IsEmpty &&
            world.Items.Rules.Items.TryGet(held.ItemId, out ItemArchetype? archetype) &&
            archetype.Category == ItemCategory.Placeable &&
            archetype.PlaceableStructureType != 0)
        {
            type = (StructureKind)archetype.PlaceableStructureType;
            return true;
        }

        type = StructureKind.None;
        return false;
    }

    private static void DrawFootprintArt(
        GeometryBatch batch,
        IVectorArtLibrary? art,
        StructureKind type,
        int anchorX,
        int anchorY,
        int width,
        int height,
        float tileSize,
        byte alpha)
    {
        if (art is null || !art.TryGetStructure((byte)type, out CompiledStructureArt? structArt) || structArt.Shapes.Length == 0)
        {
            return;
        }

        BonePose pose = BonePose.Identity;
        float scale = tileSize / 32f;
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                Vector2 origin = new((anchorX + dx) * tileSize, (anchorY + dy) * tileSize);
                CompiledVectorShape[] shapes = structArt.Shapes;
                for (int i = 0; i < shapes.Length; i++)
                {
                    VectorRigRenderer.DrawShapeAt(batch, in shapes[i], in pose, origin, scale, scale, hitFlash: 0f, alpha: alpha);
                }
            }
        }
    }

    private static void DrawScaffold(GeometryBatch batch, RectangleF area)
    {
        const float step = 8f;
        float left = area.X + 2f;
        float top = area.Y + 2f;
        float right = area.X + area.Width - 2f;
        float bottom = area.Y + area.Height - 2f;
        for (float offset = step; offset < right - left + (bottom - top); offset += step)
        {
            // Diagonal from the left / top edge to the bottom / right edge, clipped to the footprint.
            float x0 = left + MathF.Max(0f, offset - (bottom - top));
            float y0 = MathF.Min(bottom, top + offset);
            float x1 = MathF.Min(right, left + offset);
            float y1 = top + MathF.Max(0f, offset - (right - left));
            batch.DrawLine(new Vector2(x0, y0), new Vector2(x1, y1), s_scaffold, 1f);
        }
    }

    private static void DrawProgressBar(GeometryBatch batch, RectangleF area, float progress, ColorRgba fill)
    {
        float width = MathF.Max(8f, area.Width - 6f);
        RectangleF back = new(area.X + 3f, area.Y - 7f, width, 4f);
        batch.FillRectangle(back, s_barBack);
        float filled = width * Math.Clamp(progress, 0f, 1f);
        if (filled > 0.5f)
        {
            batch.FillRectangle(new RectangleF(back.X, back.Y, filled, back.Height), fill);
        }
    }

    private static void DrawDashedRectangle(GeometryBatch batch, RectangleF rect, ColorRgba color, float thickness, float dash, float gap)
    {
        DrawDashedLine(batch, new Vector2(rect.X, rect.Y), new Vector2(rect.X + rect.Width, rect.Y), color, thickness, dash, gap);
        DrawDashedLine(batch, new Vector2(rect.X + rect.Width, rect.Y), new Vector2(rect.X + rect.Width, rect.Y + rect.Height), color, thickness, dash, gap);
        DrawDashedLine(batch, new Vector2(rect.X + rect.Width, rect.Y + rect.Height), new Vector2(rect.X, rect.Y + rect.Height), color, thickness, dash, gap);
        DrawDashedLine(batch, new Vector2(rect.X, rect.Y + rect.Height), new Vector2(rect.X, rect.Y), color, thickness, dash, gap);
    }

    private static void DrawDashedLine(GeometryBatch batch, Vector2 a, Vector2 b, ColorRgba color, float thickness, float dash, float gap)
    {
        float length = Vector2.Distance(a, b);
        if (length < 0.01f)
        {
            return;
        }

        Vector2 dir = (b - a) / length;
        for (float t = 0f; t < length; t += dash + gap)
        {
            float end = MathF.Min(length, t + dash);
            batch.DrawLine(a + (dir * t), a + (dir * end), color, thickness);
        }
    }

    private static ReadOnlySpan<char> FormatPercentLabel(string key, int percent, Span<char> buffer)
    {
        const string Placeholder = "{percent}";
        string template = GameText.Get(key);
        int idx = template.IndexOf(Placeholder, StringComparison.Ordinal);
        if (idx >= 0)
        {
            int tailLen = template.Length - idx - Placeholder.Length;
            if (idx + 11 + tailLen <= buffer.Length &&
                percent.TryFormat(buffer[idx..], out int digits, provider: CultureInfo.InvariantCulture))
            {
                template.AsSpan(0, idx).CopyTo(buffer);
                template.AsSpan(idx + Placeholder.Length).CopyTo(buffer[(idx + digits)..]);
                return buffer[..(idx + digits + tailLen)];
            }
        }

        return GameText.Format(key, new TextArg("percent", percent));
    }

    private static void DrawCenteredLabel(SpriteBatch spriteBatch, BitmapFont font, CameraRig2D cameraRig, Vector2 worldTop, ReadOnlySpan<char> label, ColorRgba color, float offsetY)
    {
        Vector2 screen = cameraRig.Camera.WorldToScreen(in worldTop);
        TextMeasureOutcome size = font.MeasureString(label, TextLayoutOptions.Default, 1f);
        spriteBatch.DrawOutlinedString(
            font,
            label,
            new Vector2(MathF.Floor(screen.X - (size.Width * 0.5f)), MathF.Floor(screen.Y - offsetY - size.Height)),
            color,
            s_textOutline,
            1,
            1f);
    }

    private static RectangleF Inset(RectangleF rect, float by) =>
        new(rect.X + by, rect.Y + by, MathF.Max(0f, rect.Width - (2f * by)), MathF.Max(0f, rect.Height - (2f * by)));
}

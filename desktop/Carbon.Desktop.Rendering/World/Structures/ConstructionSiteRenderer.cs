// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Ui.Skin;
using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Draws the building sites the client knows of (blueprints and frames) and the deconstructions, with their progress.
/// </summary>
internal sealed class ConstructionSiteRenderer
{
    private const float LabelRadiusPx = 260f;

    // Units of the bar's width, how far over the site it starts, and how far over it the label ends.
    private const float BarWidth = 56f;
    private const float BarOver = 18f;
    private const float LabelOver = 22f;
    private static readonly ColorRgba s_blueprintFill = new(59, 130, 246, 40);
    private static readonly ColorRgba s_blueprintBorder = new(96, 165, 250, 220);
    private static readonly ColorRgba s_frameBorder = new(217, 160, 82, 230);
    private static readonly ColorRgba s_scaffold = new(180, 130, 70, 170);
    private readonly List<ConstructionMarker> _markers = new(32);
    private readonly List<int> _shown = new(32);

    private StructureCatalog? _structures;

    /// <summary>Snapshots the markers known to the client for this frame.</summary>
    public void BeginFrame(IWorldConstructionView world)
    {
        _shown.Clear();
        _structures = world.StructureDefinitions;
        world.CopyConstructionMarkers(_markers);
    }

    /// <summary>Draws blueprint / frame sites and deconstruction bars in view.</summary>
    public void DrawMarkers(GeometryBatch batch, IVectorArtLibrary? art, float tileSize, in ViewBounds view, float animTime, RoofCover? cover = null, ChunkWorld2D? world = null)
    {
        for (int i = 0; i < _markers.Count; i++)
        {
            ConstructionMarker m = _markers[i];
            RectangleF area = new(m.AnchorX * tileSize, m.AnchorY * tileSize, m.Width * tileSize, m.Height * tileSize);
            if (!view.Overlaps(area.X, area.Y, area.X + area.Width, area.Y + area.Height))
            {
                continue;
            }

            if (cover?.Hides(new Vector2(area.X + (area.Width * 0.5f), area.Y + (area.Height * 0.5f))) == true)
            {
                continue; // the roof over the site shows, and the site is under it
            }

            if (m.IsDeconstruction)
            {
                byte pulse = (byte)(150 + (int)(80f * (0.5f + (0.5f * MathF.Sin(animTime * 6f)))));
                batch.DrawRectangle(FootprintArt.Inset(area, 1f), new ColorRgba(249, 115, 22, pulse), 1.6f);
                _shown.Add(i);
                continue;
            }

            if (world is not null && FloorSitesUnderPieces.Covers(world, m.AnchorX, m.AnchorY, m.Type))
            {
                // The chunk mesh draws it beneath the piece; only the bar and the label go on top.
            }
            else if (m.Stage == ConstructionStage.Frame)
            {
                this.DrawArt(batch, art, in m, tileSize, (byte)(70 + (int)(150f * m.Progress)));
                DrawScaffold(batch, area);
                batch.DrawRectangle(FootprintArt.Inset(area, 1f), s_frameBorder, 1.4f);
            }
            else
            {
                this.DrawArt(batch, art, in m, tileSize, 70);
                batch.FillRectangle(FootprintArt.Inset(area, 2f), s_blueprintFill);
                FootprintArt.DrawDashedRectangle(batch, FootprintArt.Inset(area, 1f), s_blueprintBorder, 1.4f, dash: 5f, gap: 3f);
            }

            _shown.Add(i);
        }
    }

    /// <summary>
    /// Draws the bar of every site <see cref="DrawMarkers"/> showed, on the screen under its label, where the night does not
    /// darken it.
    /// </summary>
    public void DrawBars(GeometryBatch batch, CameraRig2D cameraRig, OverlayScale scale, float tileSize)
    {
        foreach (int i in _shown)
        {
            ConstructionMarker m = _markers[i];
            Vector2 top = new((m.AnchorX + (m.Width * 0.5f)) * tileSize, m.AnchorY * tileSize);
            Vector2 screen = cameraRig.Camera.WorldToScreen(in top);
            float width = scale.Round(BarWidth);
            RectangleF inner = new(
                MathF.Floor(screen.X - (width * 0.5f)), MathF.Floor(screen.Y - scale.Round(BarOver)), width, scale.Line(5f));
            BarSpec bar = new(inner, m.Progress, m.IsDeconstruction ? UiPalette.DangerBorder : UiPalette.Ember);
            BarPainter.Draw(batch, in bar, scale);
        }
    }

    /// <summary>Draws the labels of the sites and deconstructions near the player (screen space).</summary>
    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, OverlayScale scale, CameraRig2D cameraRig, Vector2 playerPos, float tileSize)
    {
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
            FootprintArt.DrawCenteredLabel(spriteBatch, font, scale, cameraRig.Camera.WorldToScreen(in top), label, color, offsetY: LabelOver);
        }
    }

    private void DrawArt(GeometryBatch batch, IVectorArtLibrary? art, in ConstructionMarker m, float tileSize, byte alpha)
    {
        StructureCategory category = _structures is not null && _structures.TryGet(m.Type, out StructureDefinition definition)
            ? definition.Category
            : StructureCategory.None;
        FootprintArt.Draw(batch, art, m.Type, m.Rotation, category, m.AnchorX, m.AnchorY, tileSize, alpha);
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

    private static ReadOnlySpan<char> FormatPercentLabel(string key, int percent, Span<char> buffer)
    {
        const string Placeholder = "{percent}";
        string template = GameText.Get(key);
        int idx = template.IndexOf(Placeholder, StringComparison.Ordinal);
        if (idx >= 0)
        {
            int tailLen = template.Length - idx - Placeholder.Length;
            int digits;
            if (idx + 11 + tailLen <= buffer.Length &&
                (digits = GameText.Numbers.Quantity(percent, buffer[idx..])) > 0)
            {
                template.AsSpan(0, idx).CopyTo(buffer);
                template.AsSpan(idx + Placeholder.Length).CopyTo(buffer[(idx + digits)..]);
                return buffer[..(idx + digits + tailLen)];
            }
        }

        return GameText.Format(key, new TextArg("percent", percent));
    }
}

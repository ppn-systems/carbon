// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.World.Passes;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// Draws the wrecks, drowned temples and their chests on the bed of the sea (ADR-211 D7): clearly to a diver, as a soft
/// dark shape that stirs with the water to anyone above, with bubbles rising over them either way.
/// </summary>
internal sealed class SeaPlaceRenderer
{
    private const int Bubbles = 14;
    private const int PlainBubbles = 5;

    private const byte GhostAlpha = 0x3C;

    private static readonly ColorRgba s_core = new(0x02, 0x08, 0x12, 0xB4);
    private static readonly ColorRgba s_rim = new(0x2E, 0x7A, 0x86, 0x4C);
    private static readonly ColorRgba s_bubble = new(0xD8, 0xF2, 0xFA, 0xD0);
    private static readonly ColorRgba s_water = new(0xC8, 0xEC, 0xF6);
    private static readonly ColorRgba s_gold = new(0xFF, 0xD8, 0x80);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.Shipwreck, StructureKind.SunkenTemple, StructureKind.SeaChest);
    private readonly SeaPictures _pictures = new();
    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    /// <summary>Draws what lies on the bed, over the water's own colour and under everything that swims or sails.</summary>
    public void DrawBed(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights)
    {
        _ = _index.Refresh(frame.Chunks);
        bool diving = frame.World.LocalWater.SwimState == SwimState.Diving;
        float time = frame.Feel.ReduceMotion ? 0f : frame.Time;
        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.Shipwreck))
        {
            this.Draw(in frame, batch, _pictures.Wreck(SeaPlacePlan.Of(tx, ty)), tx, ty, diving, time, lights, 150f);
        }

        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.SunkenTemple))
        {
            this.Draw(in frame, batch, _pictures.Temple(SeaPlacePlan.Of(tx, ty)), tx, ty, diving, time, lights, 150f);
        }

        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.SeaChest))
        {
            this.Draw(in frame, batch, _pictures.Chest(), tx, ty, diving, time, lights, 0f);
        }
    }

    /// <summary>Draws the bubbles that rise over the places in view.</summary>
    public void DrawBubbles(in WorldFrame frame, GeometryBatch batch)
    {
        float time = frame.Feel.ReduceMotion ? 0f : frame.Time;
        float cell = CellFor(ArtOf(in frame));
        bool diving = frame.World.LocalWater.SwimState == SwimState.Diving;
        int count = frame.Plain ? PlainBubbles : Bubbles;
        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.Shipwreck))
        {
            DrawBubbles(in frame, batch, tx, ty, cell, time, count, diving);
        }

        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.SunkenTemple))
        {
            DrawBubbles(in frame, batch, tx, ty, cell, time, count, diving);
        }
    }

    private static void DrawBubbles(
        in WorldFrame frame, GeometryBatch batch, int tx, int ty, float cell, float time, int count, bool diving)
    {
        float tile = frame.TileSize;
        Vector2 centre = new((tx + 0.5f) * tile, (ty + 0.5f) * tile);
        RectangleF near = new(centre.X - (tile * 9f), centre.Y - (tile * 9f), tile * 18f, tile * 18f);
        if (!frame.View.Rect.Overlaps(near))
        {
            return;
        }

        for (int i = 0; i < count; i++)
        {
            // Each comes from its own crack, again and again.
            float turn = ((time * (0.22f + (CellHash.Value(i, tx) * 0.16f))) + CellHash.Value(i, ty)) % 1f;
            float fade = MathF.Min(1f, MathF.Min(turn * 5f, (1f - turn) * 4f));
            float x = centre.X + ((CellHash.Value(tx + i, 5) - 0.5f) * tile * 8f) + (MathF.Sin((turn * 14f) + i) * cell);
            float y = centre.Y + ((CellHash.Value(ty + i, 9) - 0.6f) * tile * 4f) - (turn * tile * 2.2f);
            x = MathF.Round(x / cell) * cell;
            y = MathF.Round(y / cell) * cell;
            ColorRgba ink = s_bubble.WithAlpha((byte)(s_bubble.A * fade));
            if (diving && i % 3 == 0 && turn > 0.2f)
            {
                // A round one, hollow with a glint.
                batch.FillRectangle(new RectangleF(x, y - cell, cell * 2f, cell), ink);
                batch.FillRectangle(new RectangleF(x, y + (cell * 2f), cell * 2f, cell), ink);
                batch.FillRectangle(new RectangleF(x - cell, y, cell, cell * 2f), ink);
                batch.FillRectangle(new RectangleF(x + (cell * 2f), y, cell, cell * 2f), ink);
                batch.FillRectangle(new RectangleF(x, y, cell, cell), ink);
            }
            else if (!diving && turn > 0.75f)
            {
                // It breaks on the surface as a widening ring.
                float wide = cell * (1f + MathF.Round((turn - 0.75f) * 12f));
                batch.FillRectangle(new RectangleF(x - wide, y, cell, cell), ink);
                batch.FillRectangle(new RectangleF(x + wide, y, cell, cell), ink);
                batch.FillRectangle(new RectangleF(x - wide + cell, y - cell, (wide * 2f) - cell, cell), ink);
                batch.FillRectangle(new RectangleF(x - wide + cell, y + cell, (wide * 2f) - cell, cell), ink);
            }
            else
            {
                float size = cell * (i % 2 == 0 ? 2f : 1f);
                batch.FillRectangle(new RectangleF(x, y, size, size), ink);
            }
        }
    }

    private static float ArtOf(in WorldFrame frame) => frame.ArtPixel > 0f
        ? frame.ArtPixel
        : PixelArtPolicy.MinLineWorldWidth(PixelArtPolicy.AutoScale(frame.Height), frame.Camera.Camera.Zoom);

    private static float CellFor(float art) => art * Math.Max(1, (int)MathF.Round(2f / art));

    private void Draw(
        in WorldFrame frame, GeometryBatch batch, SeaPicture picture, int tx, int ty, bool diving, float time,
        List<PointLight> lights, float glow)
    {
        float art = ArtOf(in frame);
        float cell = CellFor(art);
        float tile = frame.TileSize;
        Vector2 centre = new((tx + 0.5f) * tile, (ty + 0.5f) * tile);
        Vector2 origin = WildPixels.Snap(centre - (new Vector2(picture.AnchorX, picture.AnchorY) * cell), art);
        RectangleF drawn = new(
            origin.X - (8f * cell), origin.Y - (8f * cell), (picture.Width + 16) * cell, (picture.Height + 16) * cell);
        if (!frame.View.Rect.Overlaps(drawn))
        {
            return;
        }

        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = cell;
        canvas.Origin = origin;
        canvas.Opacity = 1f;
        if (diving)
        {
            foreach (ref readonly SeaRun run in picture.Paint)
            {
                canvas.Fill(run.X, run.Y, run.Width, 1, SeaPalette.Of(run.Ink));
            }

            // A pale light of the water about a place, and the gleam of the chest.
            lights.Add(glow > 0f
                ? new PointLight(centre, glow, s_water, 0.45f)
                : new PointLight(centre, 56f, s_gold, 0.7f));
            return;
        }

        Shadow(canvas, picture.Soft, s_rim, time);
        Shadow(canvas, picture.Core, s_core, time);

        // A ghost of the thing itself in the dark, so that a ship and a fallen hall are told apart.
        foreach (ref readonly SeaRun run in picture.Paint)
        {
            canvas.Offset = Sway(run.Y, time);
            canvas.Fill(run.X, run.Y, run.Width, 1, SeaPalette.Of(run.Ink).WithAlpha(GhostAlpha));
        }

        canvas.Offset = 0;
    }

    private static int Sway(int row, float time) => (int)MathF.Round(1.6f * MathF.Sin((row / 3 * 0.9f) + (time * 1.5f)));

    // Seen through the moving surface: every few rows stand a cell aside.
    private static void Shadow(GeometryCellCanvas canvas, ReadOnlySpan<SeaRun> runs, ColorRgba colour, float time)
    {
        foreach (ref readonly SeaRun run in runs)
        {
            canvas.Offset = Sway(run.Y, time);
            canvas.Fill(run.X, run.Y, run.Width, 1, colour);
        }

        canvas.Offset = 0;
    }
}

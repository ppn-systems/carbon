// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Structures;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>
/// Draws the wrecks, drowned temples and their chests in the bed of the sea (ADR-211 D7): to a diver sunk in the colour
/// of the water, to anyone above as a faint dark shape under the moving surface, with bubbles rising over them either way.
/// </summary>
/// <param name="art">The art the water's colour is taken from.</param>
internal sealed class SeaPlaceRenderer(IVectorArtLibrary? art)
{
    private const int Bubbles = 14;
    private const int PlainBubbles = 5;

    // What the things below take their colour toward, seen from above.
    private static readonly ColorRgba s_deep = new(0x0A, 0x18, 0x2C);
    private static readonly ColorRgba s_bubble = new(0xD8, 0xF2, 0xFA, 0xD0);
    private static readonly ColorRgba s_water = new(0xC8, 0xEC, 0xF6);
    private static readonly ColorRgba s_gold = new(0xFF, 0xD8, 0x80);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.Shipwreck, StructureKind.SunkenTemple, StructureKind.SeaChest);
    private readonly SeaPictures _pictures = new();
    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    /// <summary>Draws what lies on the bed, over the water's own colour and under everything that swims or sails.</summary>
    public void DrawBed(in WorldFrame frame, GeometryBatch batch, IWorldTerrainView terrain, List<PointLight> lights, bool nightVision)
    {
        _ = _index.Refresh(frame.Chunks);
        WaterView water = terrain.LocalWater;
        float? dived = water.SwimState == SwimState.Diving ? water.Depth : null;
        float time = frame.Feel.ReduceMotion || frame.Plain ? 0f : frame.Time;
        ColorRgba body = WaterBody.ColorFor(in water, frame.Light.NightDepth, nightVision);
        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.Shipwreck))
        {
            if (_pictures.Place(PlaceKind.Shipwreck, tx, ty) is { } picture)
            {
                this.Draw(in frame, batch, picture, tx, ty, dived, body, time, lights, chest: false);
            }
        }

        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.SunkenTemple))
        {
            if (_pictures.Place(PlaceKind.SunkenTemple, tx, ty) is { } picture)
            {
                this.Draw(in frame, batch, picture, tx, ty, dived, body, time, lights, chest: false);
            }
        }

        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.SeaChest))
        {
            if (_pictures.Chest(tx, ty) is { } picture)
            {
                this.Draw(in frame, batch, picture, tx, ty, dived, body, time, lights, chest: true);
            }
        }
    }

    /// <summary>Draws the bubbles that rise over the places in view.</summary>
    public void DrawBubbles(in WorldFrame frame, GeometryBatch batch, IWorldTerrainView terrain)
    {
        float time = frame.Feel.ReduceMotion ? 0f : frame.Time;
        float cell = CellFor(ArtOf(in frame));
        bool diving = terrain.LocalWater.SwimState == SwimState.Diving;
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

    // A diver's colours go to the water the farther a thing stands up and out, and the bed goes farther than what is
    // built on it. The outlines go farthest, so that nothing stands cut out of the blue.
    private static ColorRgba Under(SeaRun run, ColorRgba water, bool chest)
    {
        float share = run.Sit.Built
            ? (chest ? 0.12f : 0.25f) + (0.08f * run.Sit.Height) + (0.07f * run.Sit.Rim)
            : 0.5f + (0.09f * run.Sit.Rim);
        if (run.Ink == SeaInk.Edge)
        {
            share += 0.24f;
        }

        ColorRgba ink = SeaPalette.Of(run.Ink);
        share = MathF.Min(share, 0.9f);
        return new ColorRgba(
            (byte)float.Lerp(ink.R, water.R, share), (byte)float.Lerp(ink.G, water.G, share),
            (byte)float.Lerp(ink.B, water.B, share), (byte)(255f * run.Sit.Alpha));
    }

    // From above the water itself shows through, so it needs no colour of its own here: what is low is the faintest.
    private static ColorRgba Above(SeaRun run, bool chest)
    {
        ColorRgba ink = SeaPalette.Of(run.Ink);
        float dark = run.Sit.Built ? 0.6f : 0.25f;
        float share = run.Sit.Built
            ? (chest ? 0.36f : 0.41f) + (0.11f * run.Sit.Height) - (0.035f * run.Sit.Rim)
            : 0.26f * run.Sit.Alpha;
        if (run.Ink == SeaInk.Edge)
        {
            share *= 0.65f;
        }

        return new ColorRgba(
            (byte)float.Lerp(ink.R, s_deep.R, dark), (byte)float.Lerp(ink.G, s_deep.G, dark),
            (byte)float.Lerp(ink.B, s_deep.B, dark), (byte)(255f * share * MathF.Min(1f, run.Sit.Alpha + 0.15f)));
    }

    // Seen through the moving surface: every few rows stand a cell aside.
    private static int Sway(int row, float time) => (int)MathF.Round(1.6f * MathF.Sin((row / 3 * 0.9f) + (time * 1.5f)));

    private void Draw(
        in WorldFrame frame, GeometryBatch batch, SeaPicture picture, int tx, int ty, float? dived, ColorRgba body, float time,
        List<PointLight> lights, bool chest)
    {
        float pixel = ArtOf(in frame);
        float cell = CellFor(pixel);
        float tile = frame.TileSize;
        Vector2 centre = new((tx + 0.5f) * tile, (ty + 0.5f) * tile);
        Vector2 origin = WildPixels.Snap(centre - (new Vector2(picture.AnchorX, picture.AnchorY) * cell), pixel);
        RectangleF drawn = new(origin.X - (2f * cell), origin.Y, (picture.Width + 4) * cell, picture.Height * cell);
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
        canvas.Offset = 0;
        int first = (int)MathF.Floor((frame.View.Rect.Y - origin.Y) / cell);
        int last = (int)MathF.Ceiling((frame.View.Rect.Bottom - origin.Y) / cell);

        // The water as a diver sees it here: the bed's ground with the blue of the deep over it.
        ColorRgba water = default;
        bool diving = dived is not null;
        if (dived is { } depth)
        {
            ColorRgba floor = WaterTint.At(art, centre, tile, depth, down: 1f);
            float share = body.A / 255f;
            water = new ColorRgba(
                (byte)float.Lerp(floor.R, body.R, share), (byte)float.Lerp(floor.G, body.G, share),
                (byte)float.Lerp(floor.B, body.B, share));
        }

        foreach (ref readonly SeaRun run in picture.Runs)
        {
            if (run.Y < first || run.Y > last)
            {
                continue;
            }

            if (diving)
            {
                canvas.Fill(run.X, run.Y, run.Width, 1, Under(run, water, chest));
                continue;
            }

            // The swell passes over it: rows stand aside, and bands of it dim and clear.
            canvas.Offset = Sway(run.Y, time);
            canvas.Opacity = 0.86f + (0.14f * MathF.Sin((run.Y * 0.11f) + (run.X * 0.028f) - (time * 1.2f)));
            canvas.Fill(run.X, run.Y, run.Width, 1, Above(run, chest));
        }

        canvas.Offset = 0;
        canvas.Opacity = 1f;
        if (diving && chest)
        {
            lights.Add(new PointLight(centre, 56f, s_gold, 0.7f));
        }
        else if (diving)
        {
            lights.Add(new PointLight(centre, 190f, s_water, 0.18f));
        }
    }
}

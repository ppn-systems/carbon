// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Props;

namespace Carbon.ScreenshotTool.Sheets;

/// <summary>
/// <c>places.bmp</c> from <c>--showcase</c>: every body of every prop on its foot line, then the shrines awake and spent,
/// lit and in black.
/// </summary>
internal sealed class PlacesSheet : IShowcaseSheet
{
    private const float Zoom = 2f;
    private const float CellWidth = 80f;
    private const float CellHeight = 68f;
    private const int Columns = 8;
    private const float ShrineZoom = 4f;

    private static readonly ColorRgba s_backdrop = new(96, 112, 82, 255);
    private static readonly ColorRgba s_foot = new(230, 60, 60, 200);

    public void Draw(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        VectorArtLibrary art = surface.Art;
        List<(CompiledPropArt Art, int Body)> bodies = [];
        foreach (MapPropKind kind in Enum.GetValues<MapPropKind>())
        {
            if (kind != MapPropKind.None && kind != MapPropKind.AncientShrine && art.TryGetProp((byte)kind, out CompiledPropArt? prop))
            {
                for (int body = 0; body < prop.GroundBodies.Length; body++)
                {
                    bodies.Add((prop, body));
                }
            }
        }

        surface.Clear(s_backdrop);
        geom.Begin(Matrix4x4.CreateScale(Zoom, Zoom, 1f) * surface.Screen);
        for (int i = 0; i < bodies.Count; i++)
        {
            (CompiledPropArt prop, int body) = bodies[i];
            Vector2 at = new((CellWidth * (i % Columns)) + (CellWidth * 0.5f), (CellHeight * (i / Columns)) + (CellHeight * 0.68f));
            CompiledVectorShape[] shapes = prop.GroundBodies[body][0];
            ShapeListPainter.Draw(geom, shapes, at, 1f, 1f);
            float foot = at.Y + PropBody.Measure(shapes).Foot;
            geom.FillRectangle(new RectangleF(at.X - 14f, foot, 28f, 1f), s_foot);
        }

        geom.End();
        Label(surface, bodies);
        surface.Save("places.bmp");
        Shrines(surface);
    }

    private static void Shrines(SheetSurface surface)
    {
        GeometryBatch geom = surface.Geometry;
        if (!surface.Art.TryGetProp((byte)MapPropKind.AncientShrine, out CompiledPropArt? shrine))
        {
            return;
        }

        surface.Clear(s_backdrop);
        geom.Begin(Matrix4x4.CreateScale(ShrineZoom, ShrineZoom, 1f) * surface.Screen);
        BonePose still = BonePose.Identity;
        for (int body = 0; body < shrine.GroundBodies.Length; body++)
        {
            CompiledVectorShape[] shapes = shrine.GroundBodies[body][0];
            for (int row = 0; row < 2; row++)
            {
                Vector2 at = new(40f + (body * 55f), 55f + (row * 70f));
                ShapePlacement placed = new(Vector2.Zero, in still, at, 1.3f, 1.3f);
                ShapeColouring colouring = new(0f, byte.MaxValue) { Brightness = row == 0 ? 0f : SpentShrines.Brightness };
                ShapeListPainter.Draw(geom, shapes, in placed, in colouring);
            }

            Vector2 black = new(205f + (body * 45f), 55f);
            ShapePlacement shadow = new(Vector2.Zero, in still, black, 1f, 1f);
            ShapeColouring ink = new(0f, byte.MaxValue) { Brightness = 0.001f };
            ShapeListPainter.Draw(geom, shapes.AsSpan(1), in shadow, in ink);
        }

        geom.End();
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        surface.Label("shrines: awake above, spent below, in black to the right", new Vector2(8f, 8f), ColorRgba.White, 1f);
        surface.Sprites.End();
        surface.Save("places_shrines.bmp");
    }

    private static void Label(SheetSurface surface, List<(CompiledPropArt Art, int Body)> bodies)
    {
        surface.Sprites.Begin(DepthSortMode.Immediate, transformMatrix: surface.Screen);
        for (int i = 0; i < bodies.Count; i++)
        {
            Vector2 at = new((CellWidth * (i % Columns) * Zoom) + 6f, (CellHeight * (i / Columns) * Zoom) + 2f);
            surface.Label($"{bodies[i].Art.Id} {bodies[i].Body}", at, ColorRgba.White, 0.7f);
        }

        surface.Sprites.End();
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;

namespace Carbon.Desktop.Tests.Fakes;

/// <summary>Draws every house in a view as the world scene does: its layers sorted by their foot lines.</summary>
internal static class RoofDrawing
{
    [ThreadStatic]
    private static List<HouseLayer>? s_layers;

    private static readonly Comparison<HouseLayer> s_byFoot = static (a, b) => a.FootY.CompareTo(b.FootY);

    public static void DrawAll(
        Houses houses, GeometryBatch batch, BuildingGrid grid, float maxX, float maxY, float time, float night, in SunShadow.State sun)
    {
        List<HouseLayer> layers = s_layers ??= new List<HouseLayer>(128);
        houses.Renderer.CollectLayers(layers, new ViewBounds(0f, 0f, maxX, maxY));
        layers.Sort(s_byFoot);
        for (int i = 0; i < layers.Count; i++)
        {
            HouseLayer layer = layers[i];
            houses.Renderer.DrawLayer(batch, grid, in layer, time, night, in sun, wind: default);
        }
    }
}

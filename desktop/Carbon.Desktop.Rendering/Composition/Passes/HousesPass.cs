// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>The houses of a frame: where the hero is among them, their shadows, lights, layers and the mask around one.</summary>
internal sealed class HousesPass(BoundWorld bound, LoadedArt art)
{
    private readonly List<HouseLayer> _layers = new(128);

    /// <summary>Follows the houses, draws their shadows, adds their lights and puts their layers into the depth order.</summary>
    public void Draw(in WorldFrame frame, GeometryBatch batch, List<PointLight> lights, DepthOrder order)
    {
        if (bound.Houses is not { } houses)
        {
            return;
        }

        // The survey's box ends at position plus size of the view's rectangle.
        ViewBounds view = ViewBounds.Of(frame.View.Rect);
        SunShadow.State sun = frame.Plain ? default : frame.Sun;
        houses.Shelf.Use(art.Library?.HouseThings);
        houses.Survey.Refresh(frame.Chunks.Buildings, in view);
        houses.Renderer.Weather = frame.Sky.Ground;
        houses.Place.Follow(frame.Chunks.Buildings, frame.Hero, frame.Camera.InteriorBlend);
        houses.Opacity.Follow(HeroOutline.LocalBox(frame.World, art.Library), frame.Dt, frame.Feel.ReduceMotion);
        houses.Renderer.DrawShadows(batch, in view, in sun);
        houses.Lights.Collect(lights, in view, frame.Time, frame.Light.Night, frame.Feel.ReduceFlashes);
        order.PutUnderRoofs(houses.Cover);
        houses.Renderer.CollectLayers(_layers, in view);
        for (int i = 0; i < _layers.Count; i++)
        {
            order.Add(new DepthKey(_layers[i].FootY, DepthKind.HouseLayer, i));
        }
    }

    public void DrawLayer(in WorldFrame frame, GeometryBatch batch, int index)
    {
        SunShadow.State sun = frame.Plain ? default : frame.Sun;
        bound.Houses!.Renderer.DrawLayer(batch, frame.Chunks.Buildings, _layers[index], frame.Time, frame.Light.Night, sun, frame.Wind);
    }

    /// <summary>Dims the yard around the house the hero is in, in a batch of its own and only when there is something.</summary>
    public void DrawMask(in WorldFrame frame, GeometryBatch batch)
    {
        if (frame.Camera.InteriorBlend <= 0.005f || bound.Houses is not { } houses)
        {
            return;
        }

        float minLine = batch.MinLineThickness;
        batch.MinLineThickness = 0f;
        batch.Begin(frame.ViewProj);
        houses.Mask.Draw(batch, frame.Chunks.Buildings, frame.Camera.InteriorBlend, frame.View.Rect, !frame.Plain);
        batch.End();
        batch.MinLineThickness = minLine;
    }
}

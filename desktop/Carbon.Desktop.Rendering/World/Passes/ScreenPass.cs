// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.World.Passes;

/// <summary>What is drawn on the screen over the world: lit glass, plates, bars, numbers, the catch, ghost and sites.</summary>
internal sealed class ScreenPass(
    LoadedArt art, WorldSky sky, WorldEntityOverlayRenderer overlays, BoundWorld bound, PropsInView props, FiguresInView figures, AimPass aim)
{
    private readonly CatchPlateRenderer _catch = new();

    public void Draw(
        in WorldFrame frame, GeometryBatch batch, SpriteBatch? sprites, in OverlayText text, List<PointLight> lights, RectangleF heroBadge)
    {
        BitmapFont? font = text.Fonts?.Ui;
        if (sprites is null || font is null)
        {
            return;
        }

        HousesInView? maskHouses = frame.Camera.InteriorBlend > 0.5f ? bound.Houses?.InView : null;
        int activeBuilding = maskHouses is not null ? bound.Houses!.Place.ActiveOrFading : -1;
        Matrix4x4 screen = ScreenProjection.TopLeft(frame.Width, frame.Height);
        // Screen-space overlays are not world geometry: the pixel-art stroke minimum (world units) does not apply.
        batch.MinLineThickness = 0f;
        batch.Begin(screen);
        // Lit glass shines over the light map, in this batch so that it costs no draw call. Indoors the yard stays dim.
        if (frame.Camera.InteriorBlend <= 0.5f)
        {
            Matrix4x4 viewProj = frame.ViewProj;
            sky.Ground.LanternGlass.Draw(
                batch, in viewProj, frame.Width, frame.Height, HeroOutline.LocalBox(frame.World, art.Library), CollectionsMarshal.AsSpan(figures.Remotes));
        }

        RectangleF kept = _catch.Layout(art.Actors.LocalCatch, frame.World, frame.Camera, font, frame.Feel.ReduceMotion, heroBadge);
        overlays.DrawGeometry(batch, in frame, in text, props.Damaged, CollectionsMarshal.AsSpan(lights), (maskHouses, activeBuilding), kept);
        _catch.DrawGeometry(batch);
        batch.End();

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: screen);
        overlays.DrawText(sprites, in frame, in text);
        _catch.DrawText(sprites, font);
        aim.DrawText(in frame, sprites, font);
        sprites.End();
    }
}

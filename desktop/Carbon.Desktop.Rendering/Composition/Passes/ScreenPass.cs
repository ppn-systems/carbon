// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Desktop.Rendering.World.Props;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;

namespace Carbon.Desktop.Rendering.Composition.Passes;

/// <summary>What is drawn on the screen over the world: lit glass, plates, bars, numbers, the catch, the contest, ghost and sites.</summary>
internal sealed class ScreenPass(
    LoadedArt art,
    WorldSky sky,
    WorldEntityOverlayRenderer overlays,
    BoundWorld bound,
    PropsInView props,
    FiguresInView figures,
    AimPass aim)
{
    private readonly CatchPlateRenderer _catch = new();
    private readonly BaitSignRenderer _bait = new();
    private readonly FishFightRenderer _fight = new();

    public void Draw(
        in WorldFrame frame, GeometryBatch batch, SpriteBatch? sprites, in OverlayText text, List<PointLight> lights, IWorldReadModel world)
    {
        BitmapFont? font = text.Fonts?.Ui;
        if (sprites is null || font is null)
        {
            return;
        }

        HousesInView? maskHouses = frame.Camera.InteriorBlend > 0.5f ? bound.Houses?.InView : null;
        int activeBuilding = maskHouses is not null ? bound.Houses!.Place.ActiveOrFading : -1;
        FigureViews views = new(world, world, world, world.Season);
        HeroViews own = new(world, world.Rift);
        PlateRoll roll = new(world.Quests, world, world.Achievements, world);
        Matrix4x4 screen = ScreenProjection.TopLeft(frame.Width, frame.Height);
        // Text is written in layout units, so that a font baked at the UI scale lands texel on pixel.
        OverlayScale scale = new(text.UiScale);
        Matrix4x4 units = ScreenProjection.TopLeft(frame.Width / scale.Pixels, frame.Height / scale.Pixels);
        // Screen-space overlays are not world geometry: the pixel-art stroke minimum (world units) does not apply.
        batch.MinLineThickness = 0f;
        batch.Begin(screen);
        // Lit glass shines over the light map, in this batch so that it costs no draw call. Indoors the yard stays dim.
        if (frame.Camera.InteriorBlend <= 0.5f)
        {
            Matrix4x4 viewProj = frame.ViewProj;
            sky.Ground.LanternGlass.Draw(
                batch, in viewProj, frame.Width, frame.Height, HeroOutline.LocalBox(views, own, art.Library), CollectionsMarshal.AsSpan(figures.Remotes));
        }

        RectangleF kept = _catch.Layout(art.Actors.LocalCatch, world, frame.Camera, font, scale, frame.Feel.ReduceMotion);
        OverlayFrame over = overlays.FrameOf(in frame, in text, lights, (maskHouses, activeBuilding), kept);
        _bait.Layout(world, world, frame.Camera, font, scale);
        _fight.Layout(
            world, frame.Camera, font, scale, frame.Width, frame.Height, new FightMoment(frame.Time, frame.Dt, frame.Feel, frame.Plain));
        overlays.DrawGeometry(batch, in over, props.Damaged, in views, in own, in roll);
        _catch.DrawGeometry(batch);
        _bait.DrawGeometry(batch, art.Library);
        aim.DrawBars(in frame, batch, scale);
        _fight.DrawGeometry(batch);
        batch.End();

        sprites.Begin(DepthSortMode.Immediate, transformMatrix: units);
        overlays.DrawText(sprites, in over, world);
        _catch.DrawText(sprites, font);
        _bait.DrawText(sprites, font);
        aim.DrawText(in frame, sprites, font, scale);
        _fight.DrawText(sprites, font);
        sprites.End();
    }
}

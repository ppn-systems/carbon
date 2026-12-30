// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// Draws the lanterns a <see cref="StallLampLayout"/> hangs and adds their lights. Each lantern lights its own place from its
/// glass, and once the gloom is past dusk its glass is handed to the <see cref="LanternGlassPainter"/>, so that it shines. Where the picture
/// is plain, two lanterns of one stall share one light and no glass shines.
/// </summary>
internal sealed class PillarLampRenderer
{
    private const float DuskGloom = 0.35f;
    private const float NightGloom = 0.55f;

    /// <summary>The most lanterns that light and shine in one view, the nearest to its centre first.</summary>
    internal const int MostLit = 24;

    private static readonly ColorRgba s_frame = new(0x2B, 0x24, 0x20);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.RoofPillar);
    private readonly StallLampLayout _layout = new();
    private readonly List<(float Distance, int Lantern)> _near = [];
    private readonly LanternGlassPainter _glass = new();

    /// <summary>Gets where the lanterns hang, as of the last <see cref="Draw"/>.</summary>
    internal StallLampLayout Layout => _layout;

    /// <summary>Gets what draws the shining glasses over the light map, as of the last <see cref="Draw"/>.</summary>
    internal LanternGlassPainter Glass => _glass;

    /// <summary>Draws the lanterns in view and adds the lights that reach it.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="chunkWorld">The world.</param>
    /// <param name="world">Which kind of world it is.</param>
    /// <param name="lights">The frame's lights.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="scene">What the frame is drawn under.</param>
    /// <param name="gloom">How much lamps show, 0..1.</param>
    /// <param name="rich">Whether each lantern has its own light and shining glass; otherwise a stall shares one light.</param>
    public void Draw(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        WorldKind world,
        List<PointLight> lights,
        in RectangleF view,
        in FireScene scene,
        float gloom,
        bool rich)
    {
        ArgumentNullException.ThrowIfNull(batch);
        ArgumentNullException.ThrowIfNull(chunkWorld);
        if (_index.Refresh(chunkWorld))
        {
            _layout.Hang(chunkWorld, world, _index.GetSpan(StructureKind.RoofPillar));
        }

        float tileSize = chunkWorld.TileSize;
        float cell = scene.Cell;
        for (int i = 0; i < _layout.Lanterns.Count; i++)
        {
            (int tx, int ty) = _layout.Lanterns[i];
            Vector2 at = StallLampLayout.GlassOf(tx, ty, tileSize);
            if (at.X < view.X - tileSize || at.X > view.X + view.Width + tileSize ||
                at.Y < view.Y - tileSize || at.Y > view.Y + view.Height + tileSize)
            {
                continue;
            }

            Vector2 origin = WildPixels.Snap(at - new Vector2(cell * 1.5f, cell * 2f), cell);
            WildPixels.Block(batch, origin, 0, 0, 3, 4, s_frame, cell);
            WildPixels.Block(batch, origin, 0, 1, 3, 2, LanternGlassPainter.Pane, cell);
            WildPixels.Block(batch, origin, 1, 1, 1, 2, LanternGlassPainter.Core, cell);
        }

        float share = Math.Clamp((gloom - DuskGloom) / (NightGloom - DuskGloom), 0f, 1f);
        _glass.Begin(share, cell, tileSize);
        if (share <= 0f)
        {
            return;
        }

        if (rich)
        {
            this.ShineEach(lights, tileSize, in view, in scene, share);
        }
        else
        {
            StationLight shared = StationLights.PairLamp;
            for (int i = 0; i < _layout.Lamps.Count; i++)
            {
                float seed = AmbientAnimator.Hash01(2003u, i);
                StationLights.Shine(lights, in shared, _layout.Lamps[i], scene.Time, seed, scene.SteadyLight, in view, share);
            }
        }
    }

    private void ShineEach(
        List<PointLight> lights, float tileSize, in RectangleF view, in FireScene scene, float share)
    {
        Vector2 centre = new(view.X + (view.Width * 0.5f), view.Y + (view.Height * 0.5f));
        _near.Clear();
        for (int i = 0; i < _layout.Lanterns.Count; i++)
        {
            _near.Add((Vector2.DistanceSquared(StallLampLayout.GlassOf(_layout.Lanterns[i].Tx, _layout.Lanterns[i].Ty, tileSize), centre), i));
        }

        CollectionsMarshal.AsSpan(_near).Sort();
        StationLight lamp = StationLights.StallLamp;
        for (int n = 0; n < Math.Min(MostLit, _near.Count); n++)
        {
            int i = _near[n].Lantern;
            Vector2 at = StallLampLayout.GlassOf(_layout.Lanterns[i].Tx, _layout.Lanterns[i].Ty, tileSize);
            int before = lights.Count;
            StationLights.Shine(lights, in lamp, at, scene.Time, AmbientAnimator.Hash01(2003u, i), scene.SteadyLight, in view, share);
            if (lights.Count > before)
            {
                _glass.Add(at);
            }
        }
    }
}

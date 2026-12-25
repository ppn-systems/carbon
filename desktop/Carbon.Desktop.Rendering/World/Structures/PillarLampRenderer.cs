// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>Draws the lanterns a <see cref="StallLampLayout"/> hangs, and adds their lights.</summary>
internal sealed class PillarLampRenderer
{
    private const float DuskGloom = 0.35f;
    private const float NightGloom = 0.55f;

    private static readonly ColorRgba s_frame = new(0x2B, 0x24, 0x20);
    private static readonly ColorRgba s_glass = new(0xFF, 0xC6, 0x6B);
    private static readonly ColorRgba s_core = new(0xFF, 0xF0, 0xC0);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.RoofPillar);
    private readonly StallLampLayout _layout = new();

    /// <summary>Gets where the lanterns hang, as of the last <see cref="Draw"/>.</summary>
    internal StallLampLayout Layout => _layout;
    /// <summary>Draws the lanterns in view and adds the lights that reach it.</summary>
    /// <param name="batch">The batch to draw into.</param>
    /// <param name="chunkWorld">The world.</param>
    /// <param name="world">Which kind of world it is.</param>
    /// <param name="lights">The frame's lights.</param>
    /// <param name="view">The view in world units.</param>
    /// <param name="scene">What the frame is drawn under.</param>
    /// <param name="gloom">How much lamps show, 0..1.</param>
    public void Draw(
        GeometryBatch batch,
        ChunkWorld2D chunkWorld,
        WorldKind world,
        List<PointLight> lights,
        in RectangleF view,
        in FireScene scene,
        float gloom)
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
            Vector2 at = new((tx + 0.5f) * tileSize, (ty + 0.25f) * tileSize);
            if (at.X < view.X - tileSize || at.X > view.X + view.Width + tileSize ||
                at.Y < view.Y - tileSize || at.Y > view.Y + view.Height + tileSize)
            {
                continue;
            }

            Vector2 origin = WildPixels.Snap(at - new Vector2(cell * 1.5f, cell * 2f), cell);
            WildPixels.Block(batch, origin, 0, 0, 3, 4, s_frame, cell);
            WildPixels.Block(batch, origin, 0, 1, 3, 2, s_glass, cell);
            WildPixels.Block(batch, origin, 1, 1, 1, 2, s_core, cell);
        }

        float share = Math.Clamp((gloom - DuskGloom) / (NightGloom - DuskGloom), 0f, 1f);
        if (share <= 0f)
        {
            return;
        }

        StationLight lamp = StationLights.StallLamp;
        for (int i = 0; i < _layout.Lamps.Count; i++)
        {
            float seed = AmbientAnimator.Hash01(2003u, i);
            StationLights.Shine(lights, in lamp, _layout.Lamps[i], scene.Time, seed, scene.SteadyLight, in view, share);
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Contracts.Common;

namespace Carbon.Desktop.Rendering.World.Structures;

/// <summary>
/// Draws the lanterns a <see cref="StallLampLayout"/> hangs and adds their lights. Each lantern lights its own place from its
/// glass, and once the gloom is past dusk its glass is drawn again over the light map, so that it shines. Where the picture
/// is plain, two lanterns of one stall share one light and no glass shines.
/// </summary>
internal sealed class PillarLampRenderer
{
    private const float DuskGloom = 0.35f;
    private const float NightGloom = 0.55f;

    /// <summary>The most lanterns that light and shine in one view, the nearest to its centre first.</summary>
    internal const int MostLit = 24;

    // An actor hides the glass when it stands south of the pillar's foot and its body covers the lantern.
    private const float ActorHalfWidth = 11f;
    private const float ActorHeight = 45f;
    private const float ActorFeet = 7f;

    private static readonly ColorRgba s_frame = new(0x2B, 0x24, 0x20);
    private static readonly ColorRgba s_glass = new(0xFF, 0xC6, 0x6B);
    private static readonly ColorRgba s_core = new(0xFF, 0xF0, 0xC0);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.RoofPillar);
    private readonly StallLampLayout _layout = new();
    private readonly List<(float Distance, int Lantern)> _near = [];
    private readonly List<Vector2> _shining = new(MostLit);
    private float _share;
    private float _cell;

    /// <summary>Gets where the lanterns hang, as of the last <see cref="Draw"/>.</summary>
    internal StallLampLayout Layout => _layout;
    /// <summary>Gets the centres of the glasses that shine over the light map, as of the last <see cref="Draw"/>.</summary>
    internal ReadOnlySpan<Vector2> Shining => CollectionsMarshal.AsSpan(_shining);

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
            Vector2 at = GlassOf((tx, ty), tileSize);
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
        _share = share;
        _cell = cell;
        _shining.Clear();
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

    /// <summary>
    /// Draws the glass and core of every shining lantern into a batch in screen pixels, over the light map. A lantern behind
    /// the hero or another figure stays behind it.
    /// </summary>
    /// <param name="batch">A batch that draws in screen pixels.</param>
    /// <param name="viewProj">The world to clip transform of the frame.</param>
    /// <param name="viewportWidth">Screen pixels across.</param>
    /// <param name="viewportHeight">Screen pixels down.</param>
    /// <param name="hero">The hero's body in world units.</param>
    /// <param name="others">The other figures in view.</param>
    public void DrawGlass(
        GeometryBatch batch,
        in Matrix4x4 viewProj,
        int viewportWidth,
        int viewportHeight,
        in RectangleF hero,
        ReadOnlySpan<RemoteEntityView> others)
    {
        ArgumentNullException.ThrowIfNull(batch);
        float cell = _cell;
        byte alpha = (byte)(255f * _share);
        ColorRgba glass = new(s_glass.R, s_glass.G, s_glass.B, alpha);
        ColorRgba core = new(s_core.R, s_core.G, s_core.B, alpha);
        foreach (Vector2 at in _shining)
        {
            Vector2 origin = WildPixels.Snap(at - new Vector2(cell * 1.5f, cell * 2f), cell);
            RectangleF pane = new(origin.X, origin.Y + cell, cell * 3f, cell * 2f);
            if (IsHidden(in pane, in hero, others))
            {
                continue;
            }

            Fill(batch, in viewProj, viewportWidth, viewportHeight, pane.X, pane.Y, pane.Width, pane.Height, glass);
            Fill(batch, in viewProj, viewportWidth, viewportHeight, pane.X + cell, pane.Y, cell, pane.Height, core);
        }
    }

    private static bool IsHidden(in RectangleF pane, in RectangleF hero, ReadOnlySpan<RemoteEntityView> others)
    {
        // The lantern hangs a quarter tile into its pillar's tile, whose foot is three quarters of a tile further south.
        float foot = pane.Y + 24f;
        if (hero.Y + hero.Height > foot && hero.Overlaps(pane))
        {
            return true;
        }

        foreach (ref readonly RemoteEntityView other in others)
        {
            float feet = other.Position.Y + ActorFeet;
            if (feet > foot
                && new RectangleF(other.Position.X - ActorHalfWidth, feet - ActorHeight, ActorHalfWidth * 2f, ActorHeight).Overlaps(pane))
            {
                return true;
            }
        }

        return false;
    }

    private static void Fill(
        GeometryBatch batch, in Matrix4x4 viewProj, int width, int height, float x, float y, float w, float h, ColorRgba color)
    {
        Vector2 from = Screen(new Vector2(x, y), in viewProj, width, height);
        Vector2 to = Screen(new Vector2(x + w, y + h), in viewProj, width, height);
        batch.FillRectangle(new RectangleF(from.X, from.Y, to.X - from.X, to.Y - from.Y), color);
    }

    private static Vector2 Screen(Vector2 world, in Matrix4x4 viewProj, int width, int height)
    {
        Vector2 clip = Vector2.Transform(world, viewProj);
        return new Vector2((clip.X + 1f) * 0.5f * width, (1f - clip.Y) * 0.5f * height);
    }

    private void ShineEach(
        List<PointLight> lights, float tileSize, in RectangleF view, in FireScene scene, float share)
    {
        Vector2 centre = new(view.X + (view.Width * 0.5f), view.Y + (view.Height * 0.5f));
        _near.Clear();
        for (int i = 0; i < _layout.Lanterns.Count; i++)
        {
            _near.Add((Vector2.DistanceSquared(GlassOf(_layout.Lanterns[i], tileSize), centre), i));
        }

        CollectionsMarshal.AsSpan(_near).Sort();
        StationLight lamp = StationLights.StallLamp;
        for (int n = 0; n < Math.Min(MostLit, _near.Count); n++)
        {
            int i = _near[n].Lantern;
            Vector2 at = GlassOf(_layout.Lanterns[i], tileSize);
            int before = lights.Count;
            StationLights.Shine(lights, in lamp, at, scene.Time, AmbientAnimator.Hash01(2003u, i), scene.SteadyLight, in view, share);
            if (lights.Count > before)
            {
                _shining.Add(at);
            }
        }
    }

    private static Vector2 GlassOf((int Tx, int Ty) pillar, float tileSize) =>
        new((pillar.Tx + 0.5f) * tileSize, (pillar.Ty + 0.25f) * tileSize);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// Draws the glass of the shining lanterns again over the light map, in screen pixels. A lantern behind the hero or another
/// figure stays behind it.
/// </summary>
internal sealed class LanternGlassPainter
{
    // How far south of its glass the foot of a pillar is, in tiles.
    private const float FootBelowGlass = 1f - StallLampLayout.GlassDepth;

    /// <summary>The colour of a lit pane.</summary>
    internal static readonly ColorRgba Pane = new(0xFF, 0xC6, 0x6B);

    /// <summary>The colour of the flame behind it.</summary>
    internal static readonly ColorRgba Core = new(0xFF, 0xF0, 0xC0);

    private readonly List<Vector2> _shining = new(PillarLampRenderer.MostLit);
    private float _share;
    private float _cell;
    private float _tileSize;

    /// <summary>Gets the centres of the glasses that shine this frame.</summary>
    internal ReadOnlySpan<Vector2> Shining => CollectionsMarshal.AsSpan(_shining);

    /// <summary>Starts a frame's glasses, none yet.</summary>
    /// <param name="share">How bright they are, 0..1.</param>
    /// <param name="cell">The art pixel they are drawn with.</param>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    public void Begin(float share, float cell, float tileSize)
    {
        _share = share;
        _cell = cell;
        _tileSize = tileSize;
        _shining.Clear();
    }

    /// <summary>Lets the glass at <paramref name="at"/> shine.</summary>
    public void Add(Vector2 at) => _shining.Add(at);

    /// <summary>Lets no glass shine: the view shows no lanterns.</summary>
    public void Clear() => _shining.Clear();

    /// <summary>Draws the glass and core of every shining lantern into a batch in screen pixels.</summary>
    /// <param name="batch">A batch that draws in screen pixels.</param>
    /// <param name="viewProj">The world to clip transform of the frame.</param>
    /// <param name="viewportWidth">Screen pixels across.</param>
    /// <param name="viewportHeight">Screen pixels down.</param>
    /// <param name="hero">The hero's body in world units.</param>
    /// <param name="others">The other figures in view.</param>
    public void Draw(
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
        foreach (Vector2 at in _shining)
        {
            Vector2 origin = WildPixels.Snap(at - new Vector2(cell * 1.5f, cell * 2f), cell);
            RectangleF pane = new(origin.X, origin.Y + cell, cell * 3f, cell * 2f);
            if (this.IsHidden(in pane, at.Y + (FootBelowGlass * _tileSize), in hero, others))
            {
                continue;
            }

            Fill(batch, in viewProj, viewportWidth, viewportHeight, pane, Pane with { A = alpha });
            Fill(batch, in viewProj, viewportWidth, viewportHeight, pane with { X = pane.X + cell, Width = cell }, Core with { A = alpha });
        }
    }

    // A figure hides the glass when it stands south of the pillar's foot and its body covers the pane.
    private bool IsHidden(in RectangleF pane, float foot, in RectangleF hero, ReadOnlySpan<RemoteEntityView> others)
    {
        if (hero.Y + hero.Height > foot && hero.Overlaps(pane))
        {
            return true;
        }

        foreach (ref readonly RemoteEntityView other in others)
        {
            RectangleF body = HeroOutline.BoxAt(other.Position, HeroOutline.PersonHeight);
            if (body.Y + body.Height > foot && body.Overlaps(pane))
            {
                return true;
            }
        }

        return false;
    }

    private static void Fill(GeometryBatch batch, in Matrix4x4 viewProj, int width, int height, in RectangleF area, ColorRgba color)
    {
        Vector2 from = Screen(new Vector2(area.X, area.Y), in viewProj, width, height);
        Vector2 to = Screen(new Vector2(area.X + area.Width, area.Y + area.Height), in viewProj, width, height);
        batch.FillRectangle(new RectangleF(from.X, from.Y, to.X - from.X, to.Y - from.Y), color);
    }

    private static Vector2 Screen(Vector2 world, in Matrix4x4 viewProj, int width, int height)
    {
        Vector2 clip = Vector2.Transform(world, viewProj);
        return new Vector2((clip.X + 1f) * 0.5f * width, (1f - clip.Y) * 0.5f * height);
    }
}

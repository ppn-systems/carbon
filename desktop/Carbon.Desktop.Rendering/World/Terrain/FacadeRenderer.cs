// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Structures;
using static Carbon.Desktop.Rendering.World.Terrain.RoofRenderer;

namespace Carbon.Desktop.Rendering.World.Terrain;

/// <summary>
/// Draws the front of a roofed house, facing the camera (<see cref="HouseFrontLayout"/>): a wall of the roof style's
/// material in the strip the roof leaves free, its doors, windows and shop sign, the shadow the house casts, and the
/// window light at night. Drawing does not allocate.
/// </summary>
internal sealed class FacadeRenderer
{
    /// <summary>UI: night strength above which the windows are lit and light the ground.</summary>
    internal const float LitAt = 0.35f;

    /// <summary>UI: most window lights per house.</summary>
    internal const int MaxLightsPerHouse = 3;

    // Shared with the roof, which draws the side doors and the chimney.
    internal static readonly ColorRgba Stone = new(140, 144, 154, 255);
    internal static readonly ColorRgba StoneShade = new(98, 102, 111, 255);
    internal static readonly ColorRgba Frame = new(62, 39, 22, 255);
    internal static readonly ColorRgba WoodDoor = new(122, 74, 36, 255);

    private const int MaxPosts = 12;
    private const int MaxFullDoors = 4;
    private const float ShadowLength = 28f;
    private const float LowShadowStrip = 5f;
    private const float FrameSize = 12f;

    private static readonly ColorRgba s_plaster = new(216, 195, 154, 255);
    private static readonly ColorRgba s_beam = new(90, 59, 36, 255);
    private static readonly ColorRgba s_clay = new(201, 154, 99, 255);
    private static readonly ColorRgba s_clayShade = new(172, 126, 82, 255);
    private static readonly ColorRgba s_plinth = new(58, 42, 30, 255);
    private static readonly ColorRgba s_wallLight = new(255, 242, 205, 80);
    private static readonly ColorRgba s_wallShade = new(32, 30, 62, 70);
    private static readonly ColorRgba s_glass = new(43, 58, 85, 255);
    private static readonly ColorRgba s_glint = new(143, 180, 216, 255);
    private static readonly ColorRgba s_glassLit = new(255, 198, 107, 255);
    private static readonly ColorRgba s_glassCore = new(255, 230, 168, 255);
    private static readonly ColorRgba s_eaveShadow = new(0, 0, 0, 85);
    private static readonly ColorRgba s_stoneDoor = new(118, 124, 136, 255);
    private static readonly ColorRgba s_metalDoor = new(91, 98, 112, 255);
    private static readonly ColorRgba s_doorDark = new(26, 18, 12, 255);
    private static readonly ColorRgba s_brass = new(224, 202, 152, 255);
    private static readonly ColorRgba s_outline = new(20, 24, 36, 255);
    private static readonly ColorRgba s_iron = new(55, 60, 68, 255);
    private static readonly ColorRgba s_coin = new(238, 160, 52, 255);
    private static readonly ColorRgba s_coinLight = new(255, 214, 110, 255);

    private readonly float _tileSize;
    private readonly HouseFrontLayout _layout;
    private readonly Vector2[] _poly = new Vector2[4];

    /// <summary>Initializes a new instance of the <see cref="FacadeRenderer"/> class.</summary>
    /// <param name="tileSize">Tile edge in world pixels.</param>
    /// <param name="layout">Where the fronts are.</param>
    public FacadeRenderer(float tileSize, HouseFrontLayout layout)
    {
        _tileSize = tileSize;
        _layout = layout;
    }

    /// <summary>Draws the shadow of a house on the ground, before any house is drawn.</summary>
    public void DrawShadow(GeometryBatch batch, int room, in SunShadow.State sun, float alpha)
    {
        ReadOnlySpan<HouseFrontLayout.Span> spans = _layout.SpansOf(room);
        for (int i = 0; i < spans.Length; i++)
        {
            float x0 = spans[i].X0 * _tileSize;
            float x1 = spans[i].X1 * _tileSize;
            float y1 = (spans[i].Row + 1) * _tileSize;

            // No sun state (Low preset): a fixed strip under the front.
            if (sun.Length <= 0f)
            {
                batch.FillRectangle(new RectangleF(x0, y1, x1 - x0, LowShadowStrip), SunShadow.Shade(70).WithAlphaFactor(alpha));
                continue;
            }

            byte dark = (byte)Math.Clamp(70f * sun.Opacity * alpha, 0f, 255f);
            if (dark == 0)
            {
                continue;
            }

            Vector2 cast = sun.Direction * (ShadowLength * sun.Length);
            _poly[0] = new Vector2(x0, y1 - 4f);
            _poly[1] = new Vector2(x1, y1 - 4f);
            _poly[2] = new Vector2(x1, y1) + cast;
            _poly[3] = new Vector2(x0, y1) + cast;
            batch.FillConvexPolygon(_poly, SunShadow.Shade(dark));
        }
    }

    /// <summary>Draws the front of a room and returns how many quads it took.</summary>
    public int DrawFront(GeometryBatch batch, BuildingGrid grid, int room, in RoofRoom info, float night, float alpha)
    {
        int quads = 0;
        ReadOnlySpan<HouseFrontLayout.Span> spans = _layout.SpansOf(room);
        ReadOnlySpan<HouseFrontLayout.Window> windows = _layout.WindowsOf(room);
        int doors = 0;
        for (int i = 0; i < spans.Length; i++)
        {
            quads += this.DrawWall(batch, spans[i], info.Style, windows, alpha);
            for (int column = spans[i].X0; column < spans[i].X1; column++)
            {
                if (TryGetDoor(grid, column, spans[i].Row, out StructureTile door))
                {
                    quads += this.DrawDoor(batch, column, spans[i].Row, in door, plain: ++doors > MaxFullDoors, alpha);
                }
            }
        }

        for (int i = 0; i < windows.Length; i++)
        {
            quads += DrawWindow(batch, in windows[i], night > LitAt, alpha);
        }

        int sign = _layout.SignColumnOf(room);
        if (sign != int.MinValue)
        {
            float cx = (sign + 0.5f) * _tileSize;
            quads += DrawSign(batch, info.Emblem, cx, ((_layout.SignRowOf(room) + 1) * _tileSize) - HouseFrontLayout.Height, alpha);
        }

        // The eave throws its shadow over the top of the front.
        for (int i = 0; i < spans.Length; i++)
        {
            float y = ((spans[i].Row + 1) * _tileSize) - HouseFrontLayout.Height;
            batch.FillRectangle(new RectangleF(spans[i].X0 * _tileSize, y, (spans[i].X1 - spans[i].X0) * _tileSize, 4f), s_eaveShadow.WithAlphaFactor(alpha));
            quads++;
        }

        return quads;
    }

    /// <summary>Adds the light of up to <paramref name="budget"/> lit windows of a room and returns how many it added.</summary>
    public int AddLights(List<PointLight> lights, int room, int budget)
    {
        ReadOnlySpan<HouseFrontLayout.Window> windows = _layout.WindowsOf(room);
        int added = 0;
        for (int i = 0; i < windows.Length && added < budget; i++)
        {
            if (!windows[i].Dark)
            {
                lights.Add(new PointLight(new Vector2(windows[i].X, windows[i].Y + 6f), 56f, new ColorRgba(255, 186, 104), 0.55f));
                added++;
            }
        }

        return added;
    }

    private static bool TryGetDoor(BuildingGrid grid, int x, int y, out StructureTile door) =>
        HouseFrontLayout.TryGetDoor(grid, x, y, out door);

    private int DrawWall(GeometryBatch batch, HouseFrontLayout.Span span, RoofStyle style, ReadOnlySpan<HouseFrontLayout.Window> windows, float alpha)
    {
        float x = span.X0 * _tileSize;
        float width = (span.X1 - span.X0) * _tileSize;
        float y1 = (span.Row + 1) * _tileSize;
        float y = y1 - HouseFrontLayout.Height;
        bool stone = style is RoofStyle.SnowSlate or RoofStyle.Metal;
        ColorRgba wall = stone ? Stone : style == RoofStyle.FlatClay ? s_clay : s_plaster;

        Fill(batch, x, y, width, HouseFrontLayout.Height, wall, alpha);
        Fill(batch, x, y + 4f, width, 2f, s_wallLight, alpha);
        Fill(batch, x, y1 - 8f, width, 5f, s_wallShade.WithAlphaFactor(0.5f), alpha);
        int quads = 3;

        if (stone)
        {
            // Two courses with staggered joints, one every second stone of the run.
            Fill(batch, x, y + 11f, width, 1f, StoneShade, alpha);
            Fill(batch, x, y + 19f, width, 1f, StoneShade, alpha);
            quads += 2;
            int joints = Math.Min((int)(width / 16f), 18);
            float step = width / joints;
            for (int i = 0; i < joints; i++)
            {
                int course = i * 2 % 3;
                Fill(batch, x + (i * step) + 7f, y + 4f + (course * 8f), 1f, 7f, StoneShade, alpha);
                quads++;
            }
        }
        else if (style == RoofStyle.FlatClay)
        {
            // Trowel patches in clusters.
            for (float at = x + 9f; at < x + width - 14f && quads < 14; at += 46f)
            {
                Fill(batch, at, y + 9f, 9f, 2f, s_clayShade, alpha);
                Fill(batch, at + 4f, y + 12f, 7f, 2f, s_clayShade, alpha);
                Fill(batch, at + 2f, y + 8f, 6f, 1f, s_wallLight, alpha);
                quads += 3;
            }
        }
        else
        {
            // Timber frame: a post on every tile edge that no window covers, and a brace at each end.
            // A long wall spaces its posts out rather than drawing more than the cap.
            int step = ((span.X1 - span.X0) / MaxPosts) + 1;
            for (int column = span.X0; column <= span.X1; column += step)
            {
                float at = column * _tileSize;
                if (CoveredByWindow(windows, at))
                {
                    continue;
                }

                float left = Math.Clamp(at - 1.5f, x, x + width - 3f);
                Fill(batch, left, y, 3f, HouseFrontLayout.Height - 3f, s_beam, alpha);
                Fill(batch, left, y + 4f, 1f, HouseFrontLayout.Height - 7f, s_wallLight, alpha);
                quads += 2;
            }

            Fill(batch, x, y + 3f, width, 2f, s_beam, alpha);
            quads++;
        }

        Fill(batch, x, y, 2f, HouseFrontLayout.Height - 3f, s_wallLight, alpha);
        Fill(batch, x + width - 2f, y, 2f, HouseFrontLayout.Height - 3f, s_wallShade, alpha);
        Fill(batch, x, y1 - 3f, width, 3f, s_plinth, alpha);
        Fill(batch, x, y1 - 3f, width, 1f, s_wallLight, alpha);
        return quads + 4;
    }

    private static bool CoveredByWindow(ReadOnlySpan<HouseFrontLayout.Window> windows, float x)
    {
        for (int i = 0; i < windows.Length; i++)
        {
            if (MathF.Abs(windows[i].X - x) < 9f)
            {
                return true;
            }
        }

        return false;
    }

    private int DrawDoor(GeometryBatch batch, int column, int row, in StructureTile door, bool plain, float alpha)
    {
        float cx = (column + 0.5f) * _tileSize;
        float y1 = (row + 1) * _tileSize;
        ColorRgba leaf = door.Type == StructureKind.StoneDoor ? s_stoneDoor : door.Type == StructureKind.MetalDoor ? s_metalDoor : WoodDoor;

        // A wall of doors draws the later ones as a frame and a leaf.
        if (plain)
        {
            Fill(batch, cx - 10f, y1 - 25f, 20f, 25f, Frame, alpha);
            Fill(batch, cx - 8f, y1 - 23f, 16f, 21f, door.DoorState == DoorState.Closed ? leaf : s_doorDark, alpha);
            return 2;
        }

        Fill(batch, cx - 11f, y1 - 26f, 22f, 26f, s_outline, alpha);
        Fill(batch, cx - 10f, y1 - 25f, 20f, 25f, Frame, alpha);
        Fill(batch, cx - 11f, y1 - 2f, 22f, 2f, s_brass.WithAlphaFactor(0.55f), alpha);
        if (door.DoorState != DoorState.Closed)
        {
            Fill(batch, cx - 8f, y1 - 23f, 16f, 21f, s_doorDark, alpha);
            Fill(batch, cx - 8f, y1 - 23f, 3f, 21f, leaf, alpha);
            return 5;
        }

        Fill(batch, cx - 8f, y1 - 23f, 16f, 21f, leaf, alpha);
        Fill(batch, cx - 8f, y1 - 23f, 16f, 2f, s_wallLight, alpha);
        Fill(batch, cx - 3f, y1 - 21f, 1f, 19f, s_wallShade, alpha);
        Fill(batch, cx + 2f, y1 - 21f, 1f, 19f, s_wallShade, alpha);
        Fill(batch, cx + 4f, y1 - 13f, 2f, 3f, s_brass, alpha);
        return 8;
    }

    private static int DrawWindow(GeometryBatch batch, in HouseFrontLayout.Window window, bool night, float alpha)
    {
        float left = window.X - (FrameSize * 0.5f) - 1f;
        float top = window.Y - (FrameSize * 0.5f) - 1f;
        const float Outer = FrameSize + 2f;
        bool lit = night && !window.Dark;

        Fill(batch, left - 1f, top - 1f, Outer + 2f, Outer + 2f, s_outline, alpha);
        Fill(batch, left, top, Outer, Outer, Frame, alpha);
        Fill(batch, left + 2f, top + 2f, Outer - 4f, Outer - 4f, lit ? s_glassLit : s_glass, alpha);
        if (lit)
        {
            Fill(batch, left + 3f, top + 3f, Outer - 6f, Outer - 6f, s_glassCore, alpha);
        }
        else
        {
            // A diagonal glint in the upper left pane.
            Fill(batch, left + 4f, top + 2f, 2f, 2f, s_glint, alpha);
            Fill(batch, left + 2f, top + 4f, 2f, 2f, s_glint, alpha);
        }

        Fill(batch, window.X - 1f, top + 2f, 2f, Outer - 4f, Frame, alpha);
        Fill(batch, left + 2f, window.Y - 1f, Outer - 4f, 2f, Frame, alpha);
        Fill(batch, left - 1f, top + Outer, Outer + 2f, 2f, s_beam, alpha);
        Fill(batch, left - 1f, top + Outer, Outer + 2f, 1f, s_wallLight, alpha);
        return lit ? 8 : 9;
    }

    // A board on two chains under the eave, with the anvil of a smithy or the coin of a store.
    private static int DrawSign(GeometryBatch batch, RoofEmblem emblem, float cx, float eave, float alpha)
    {
        float top = eave + 6f;
        Fill(batch, cx - 8f, eave, 1f, 7f, s_iron, alpha);
        Fill(batch, cx + 7f, eave, 1f, 7f, s_iron, alpha);
        Fill(batch, cx - 12f, top - 1f, 24f, 16f, s_outline, alpha);
        Fill(batch, cx - 11f, top, 22f, 14f, s_beam, alpha);
        Fill(batch, cx - 11f, top, 22f, 1f, s_wallLight, alpha);
        if (emblem == RoofEmblem.Anvil)
        {
            Fill(batch, cx - 7f, top + 3f, 14f, 3f, Stone, alpha);
            Fill(batch, cx - 3f, top + 6f, 6f, 3f, Stone, alpha);
            Fill(batch, cx - 5f, top + 9f, 10f, 2f, Stone, alpha);
            return 8;
        }

        Fill(batch, cx - 3f, top + 2f, 6f, 10f, s_coin, alpha);
        Fill(batch, cx - 5f, top + 4f, 10f, 6f, s_coin, alpha);
        Fill(batch, cx - 3f, top + 4f, 6f, 6f, s_coinLight, alpha);
        Fill(batch, cx - 1f, top + 4f, 2f, 6f, s_coin, alpha);
        return 9;
    }

    private static void Fill(GeometryBatch batch, float x, float y, float width, float height, ColorRgba color, float alpha) =>
        batch.FillRectangle(new RectangleF(x, y, width, height), color.WithAlphaFactor(alpha));
}

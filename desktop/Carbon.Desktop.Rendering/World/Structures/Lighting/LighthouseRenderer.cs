// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Cells;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Frame;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>
/// The towers of the lighthouses in view and what shines from them (ADR-210 D3): each tower stands among the figures by
/// the row of its foot, its lamp turns a wide soft beam at night and in bad weather, and the post at the end of a pier
/// carries a lamp. Low quality has a still glow and no beam; Reduce Flashes turns it slowly and Reduce Motion holds it.
/// </summary>
internal sealed class LighthouseRenderer(HeroSight sight)
{
    /// <summary>Radians of the circle the beam sweeps in a second; a picture, no rule of the game.</summary>
    public const float BeamRadians = 0.55f;

    /// <summary>The same with Reduce Flashes.</summary>
    public const float SteadyBeamRadians = 0.18f;

    /// <summary>How far the beam reaches, in world units.</summary>
    public const float BeamLength = 400f;

    private const int Pieces = 3;
    private const int MostTowers = 8;
    private const float BeamHalfAngle = 0.17f;

    // The beam lies on the ground as a circle does seen from above and behind.
    private const float Squash = 0.6f;
    private const float HeldAngle = -0.5f;

    private static readonly ColorRgba s_beam = new(0xFF, 0xF0, 0xC0);
    private static readonly ColorRgba s_lamp = new(0xFF, 0xD8, 0x88);
    private static readonly ColorRgba s_flame = new(0xFF, 0xC8, 0x80);

    private readonly VisibleStructureEffectIndex _index = new(StructureKind.Lighthouse, StructureKind.MooringPost);
    private readonly Vector2[] _feet = new Vector2[MostTowers];
    private int _count;
    private GeometryCellCanvas? _canvas;
    private GeometryBatch? _batch;

    /// <summary>Gets how strong the light is: none by a clear day, all of it at night, more the harder it rains.</summary>
    public static float Strength(float night, float rain) =>
        Math.Clamp(MathF.Max((night - 0.2f) / 0.4f, rain * 1.4f), 0f, 1f);

    /// <summary>Gets the angle of the beam at a time.</summary>
    public static float AngleAt(float time, bool reduceFlashes, bool reduceMotion) =>
        reduceMotion ? HeldAngle : time * (reduceFlashes ? SteadyBeamRadians : BeamRadians) % MathF.Tau;

    /// <summary>Puts the towers in view into the depth order and adds their lights.</summary>
    public void Collect(in WorldFrame frame, List<PointLight> lights, DepthOrder order)
    {
        _count = 0;
        _ = _index.Refresh(frame.Chunks);
        float tile = frame.TileSize;
        float strength = Strength(frame.Sky.Night, frame.Sky.Rain);
        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.Lighthouse))
        {
            // The tower is one piece: it is drawn from its north-west tile.
            if (!frame.Chunks.Records.TryGetRecord(tx, ty, out StructureRecord record) || record.AnchorOffsetX != 0 || record.AnchorOffsetY != 0)
            {
                continue;
            }

            Vector2 foot = new((tx + (Pieces * 0.5f)) * tile, (ty + 2f) * tile);
            float cell = CellFor(ArtOf(in frame));
            if (_count >= MostTowers || foot.X < frame.View.MinX - BeamLength || foot.X > frame.View.MaxX + BeamLength ||
                foot.Y < frame.View.MinY - BeamLength || foot.Y > frame.View.MaxY + BeamLength - (LighthousePainter.TopRow * cell))
            {
                continue;
            }

            _feet[_count] = foot;
            order.Add(new DepthKey(foot.Y, DepthKind.Lighthouse, _count));
            _count++;
            this.Shine(in frame, lights, foot, strength);
        }

        if (strength <= 0f)
        {
            return;
        }

        foreach ((int tx, int ty) in _index.GetSpan(StructureKind.MooringPost))
        {
            // The lamp leans in over the planks, so its pool falls on the head of the pier and whoever stands there.
            Vector2 glass = new((tx * tile) + 22f, (ty * tile) - 2f);
            Vector2 pool = new((tx + 0.5f + Inward(frame.Chunks, tx, ty, 1, 0)) * tile, (ty + 0.5f + Inward(frame.Chunks, tx, ty, 0, 1)) * tile);
            if (frame.View.Rect.Overlaps(new RectangleF(pool.X - 96f, pool.Y - 96f, 192f, 192f)))
            {
                lights.Add(new PointLight(pool, 96f, s_flame, 0.7f * strength));
                lights.Add(new PointLight(glass, 30f, s_flame, 0.6f * strength));
            }
        }
    }

    /// <summary>Draws one tower, seen through where the hero stands behind it.</summary>
    public void DrawTower(in WorldFrame frame, GeometryBatch batch, int index)
    {
        if (!ReferenceEquals(_batch, batch))
        {
            _batch = batch;
            _canvas = new GeometryCellCanvas(batch);
        }

        float art = ArtOf(in frame);
        float cell = CellFor(art);
        Vector2 foot = WildPixels.Snap(_feet[index], art);
        RectangleF drawn = new(
            foot.X - (LighthousePainter.HalfWidth * cell), foot.Y + (LighthousePainter.TopRow * cell),
            LighthousePainter.HalfWidth * 2 * cell, -LighthousePainter.TopRow * cell);
        ulong key = (3UL << 62) | ((ulong)(uint)foot.X << 31) | (uint)foot.Y;
        GeometryCellCanvas canvas = _canvas!;
        canvas.CellSize = cell;
        canvas.Origin = foot;
        canvas.Opacity = sight.Trunk(key, in drawn, foot.Y) / 255f;
        LighthousePainter.Paint(canvas, LampRule.Lit(frame.Sky.Night) || Strength(frame.Sky.Night, frame.Sky.Rain) > 0.5f);
        canvas.Opacity = 1f;
    }

    /// <summary>Draws the beams over the darkened world. Each fades to nothing at its far end and its sides.</summary>
    public void DrawBeams(in WorldFrame frame, GeometryBatch batch)
    {
        float strength = Strength(frame.Sky.Night, frame.Sky.Rain);
        if (_count == 0 || strength <= 0f || frame.Plain)
        {
            return;
        }

        float angle = AngleAt(frame.Time, frame.Feel.ReduceFlashes, frame.Feel.ReduceMotion);
        float cell = CellFor(ArtOf(in frame));
        batch.Begin(frame.ViewProj);
        for (int i = 0; i < _count; i++)
        {
            Vector2 lamp = _feet[i] + new Vector2(0f, LighthousePainter.LampRow * cell);
            Fan(batch, lamp, angle, BeamHalfAngle, strength * 0.20f);
            Fan(batch, lamp, angle, BeamHalfAngle * 0.5f, strength * 0.14f);
            batch.FillRadialGradient(lamp, 30f, s_beam.WithAlpha((byte)(110f * strength)), s_beam.WithAlpha(0));
        }

        batch.End();
    }

    // The art pixel of the frame; a preset with no low-resolution target takes the one Auto would give its window, so
    // the tower is one size whatever the quality.
    private static float ArtOf(in WorldFrame frame) => frame.ArtPixel > 0f
        ? frame.ArtPixel
        : PixelArtPolicy.MinLineWorldWidth(PixelArtPolicy.AutoScale(frame.Height), frame.Camera.Camera.Zoom);

    private static float CellFor(float art) => art * Math.Max(1, (int)MathF.Round(2f / art));

    // Which way along one axis the planks go on from the corner the lamp stands on.
    private static int Inward(ChunkWorld2D world, int tx, int ty, int dx, int dy) =>
        IsDeck(world, tx + dx, ty + dy) ? dx + dy : IsDeck(world, tx - dx, ty - dy) ? -(dx + dy) : 0;

    private static bool IsDeck(ChunkWorld2D world, int tx, int ty) =>
        world.Buildings.TryGetStructure(tx, ty, out StructureTile piece) && piece.Type == StructureKind.PierDeck;

    private static Vector2 Along(float angle, float length) => new(MathF.Cos(angle) * length, MathF.Sin(angle) * length * Squash);

    // Two triangles from the lamp to a far edge that is bright in its middle and clear at its corners.
    private static void Fan(GeometryBatch batch, Vector2 lamp, float angle, float half, float alpha)
    {
        ColorRgba near = s_beam.WithAlpha((byte)(alpha * 255f));
        ColorRgba far = s_beam.WithAlpha((byte)(alpha * 90f));
        ColorRgba clear = s_beam.WithAlpha(0);
        Vector2 middle = lamp + Along(angle, BeamLength);
        batch.FillTriangle(lamp, middle, lamp + Along(angle - half, BeamLength), near, far, clear);
        batch.FillTriangle(lamp, lamp + Along(angle + half, BeamLength), middle, near, clear, far);
    }

    // The lamp's own glow, and pools of light where the beam passes over land and water.
    private void Shine(in WorldFrame frame, List<PointLight> lights, Vector2 foot, float strength)
    {
        if (strength <= 0f)
        {
            return;
        }

        float cell = CellFor(ArtOf(in frame));
        Vector2 lamp = foot + new Vector2(0f, LighthousePainter.LampRow * cell);
        lights.Add(new PointLight(lamp, 80f, s_lamp, 0.6f * strength));
        lights.Add(new PointLight(foot - new Vector2(0f, 40f), 170f, s_beam, 0.18f * strength));
        if (frame.Plain)
        {
            return;
        }

        float angle = AngleAt(frame.Time, frame.Feel.ReduceFlashes, frame.Feel.ReduceMotion);
        for (int pool = 1; pool <= 3; pool++)
        {
            float far = BeamLength * pool / 3.4f;
            lights.Add(new PointLight(lamp + Along(angle, far), 40f + (pool * 22f), s_beam, 0.28f * strength));
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Items;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.Abstractions.Configuration;

namespace Carbon.Desktop.VectorArt.Characters;

/// <summary>
/// Paints <see cref="RigPart"/> lists on one posed bone: first the outline of every silhouette part, so parts that touch
/// read as one shape, then each fill with its light and shade strips. Without a pixel target (the Low preset) the strips
/// are left out. Allocates nothing.
/// </summary>
internal readonly ref struct PartPainter
{
    // Half of the stroke lies under the fill, so this shows about one design unit of ink, as the rig's own shapes do.
    private const float StrokeWidth = 2.2f;

    private readonly GeometryBatch _batch;
    private readonly Vector2 _pivot;
    private readonly ref readonly BonePose _pose;
    private readonly float _cos;
    private readonly float _sin;
    private readonly Vector2 _origin;
    private readonly float _sx;
    private readonly float _sy;
    private readonly float _hitFlash;
    private readonly bool _shaded;

    public PartPainter(GeometryBatch batch, Vector2 pivot, in BonePose pose, Vector2 origin, float sx, float sy, float hitFlash)
    {
        _batch = batch;
        _pivot = pivot;
        _pose = ref pose;
        _cos = MathF.Cos(pose.RotRad);
        _sin = MathF.Sin(pose.RotRad);
        _origin = origin;
        _sx = sx;
        _sy = sy;
        _hitFlash = hitFlash;
        _shaded = EffectDetail.For(batch, 1f).Quality != GraphicsQuality.Low;
    }

    /// <summary>Gets or sets where the parts' own origin lies on the bone, in design units.</summary>
    public Vector2 Offset { get; init; }

    /// <summary>Gets or sets the horizontal scale of the parts about <see cref="Offset"/>; negative mirrors them.</summary>
    public float ScaleX { get; init; } = 1f;

    /// <summary>Gets or sets the design height above which nothing is drawn (a hat over hair).</summary>
    public float CutAbove { get; init; } = float.NegativeInfinity;

    /// <summary>Gets or sets the colour of the lit edge in place of the piece's own light; transparent keeps the own one.</summary>
    public ColorRgba Aura { get; init; }

    public void Draw(ReadOnlySpan<RigPart> parts, in PartColours colours)
    {
        Span<Vector2> screen = stackalloc Vector2[RigPart.MaxPoints + 2];
        ColorRgba ink = HitFlash.Apply(RigSpace.Outline, _hitFlash * 0.45f);
        float stroke = StrokeWidth * MathF.Abs(_sx);
        for (int p = 0; p < parts.Length; p++)
        {
            if (!parts[p].Outlined)
            {
                continue;
            }

            int count = this.Place(parts[p].Points, screen);
            for (int i = 0; i < count; i++)
            {
                _batch.DrawLine(screen[i], screen[(i + 1) % count], ink, stroke);
            }
        }

        // The light comes from the upper left on screen, so a mirrored part swaps its two strips.
        bool mirrored = _sx * this.ScaleX < 0f;
        for (int p = 0; p < parts.Length; p++)
        {
            RigPart part = parts[p];
            ColorRgba fill = colours.Of(part.Tone);
            this.Fill(part.Points, screen, fill);
            if (_shaded && part.LeftStrip.Length > 0)
            {
                (ColorRgba light, ColorRgba dark) = ShadeRamp.For(fill);
                this.Fill(mirrored ? part.RightStrip : part.LeftStrip, screen, this.Aura.A > 0 ? this.Aura : light);
                this.Fill(mirrored ? part.LeftStrip : part.RightStrip, screen, dark);
            }
        }
    }

    private void Fill(ReadOnlySpan<Vector2> local, Span<Vector2> screen, ColorRgba colour)
    {
        int count = local.Length >= 3 ? this.Place(local, screen) : 0;
        if (count >= 3)
        {
            _batch.FillConvexPolygon(screen[..count], HitFlash.Apply(colour, _hitFlash));
        }
    }

    private int Place(ReadOnlySpan<Vector2> local, Span<Vector2> screen)
    {
        Span<Vector2> design = stackalloc Vector2[RigPart.MaxPoints + 2];
        for (int i = 0; i < local.Length; i++)
        {
            design[i] = this.Offset + new Vector2(local[i].X * this.ScaleX, local[i].Y);
        }

        ReadOnlySpan<Vector2> points = design[..local.Length];
        Span<Vector2> cut = stackalloc Vector2[RigPart.MaxPoints + 3];
        if (!float.IsNegativeInfinity(this.CutAbove))
        {
            int kept = RigPart.Cut(points, cut, this.CutAbove, keepBelow: false, horizontal: true);
            if (kept < 3)
            {
                return 0;
            }

            points = cut[..Math.Min(kept, screen.Length)];
        }

        for (int i = 0; i < points.Length; i++)
        {
            screen[i] = RigSpace.Transform(points[i], _pivot, in _pose, _origin, _sx, _sy, _cos, _sin);
        }

        return points.Length;
    }
}

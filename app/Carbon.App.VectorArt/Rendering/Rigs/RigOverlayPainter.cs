// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Painting;
using Carbon.App.VectorArt.Rendering.Shapes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.VectorArt.Rendering.Rigs;

/// <summary>
/// Paints what rank, rage and night add to a monster rig: the mark above its head, glowing eyes and the flames of a rage.
/// Painted geometry only: never a scene light.
/// </summary>
internal static class RigOverlayPainter
{
    private static readonly ColorRgba s_horn = new(192, 132, 252, 255);
    private static readonly ColorRgba s_shardLight = new(255, 138, 166, 255);
    private static readonly ColorRgba s_flame = new(255, 59, 48, 255);
    private static readonly ColorRgba s_flameEdge = new(179, 38, 30, 255);
    private static readonly ColorRgba s_flameCore = new(255, 213, 160, 255);

    /// <summary>
    /// Gets the phase the overlays ask for. The dead wear the <c>fallen</c> art where <paramref name="rig"/> has one, even
    /// one that died enraged; a rig without it dies as it fought.
    /// </summary>
    internal static RigPhase PhaseOf(RigOverlay overlays, CompiledVectorRig? rig = null) =>
        (overlays & RigOverlay.Fallen) != 0 && rig?.FallenArt is not null ? RigPhase.Fallen
        : (overlays & RigOverlay.Rage) != 0 ? RigPhase.Rage
        : (overlays & RigOverlay.BossPhaseTwo) != 0 ? RigPhase.Second
        : (overlays & RigOverlay.Fallen) != 0 ? RigPhase.Fallen
        : (overlays & RigOverlay.Struck) != 0 ? RigPhase.Struck
        : RigPhase.Calm;

    /// <summary>Paints what lies behind the whole figure: the night aura.</summary>
    internal static void DrawBehind(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        float time,
        byte alpha,
        RigOverlay overlays)
    {
        if ((overlays & RigOverlay.NightGlow) != 0 && !(PhaseOf(overlays, rig) == RigPhase.Fallen && rig.FallenArt is not null))
        {
            DrawNightAura(batch, rig, in bones[(int)VectorBoneId.Body], origin, sx, sy, view, time, alpha, GlowOf(rig, overlays));
        }
    }

    /// <summary>Paints what lies over the body: glowing eyes and the mark of the rank.</summary>
    internal static void DrawInFront(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        RigView view,
        float time,
        byte alpha,
        RigOverlay overlays)
    {
        ref readonly BonePose head = ref bones[(int)VectorBoneId.Head];
        // A dead look has put its eyes out.
        bool eyesOut = PhaseOf(overlays, rig) == RigPhase.Fallen && rig.FallenArt is not null;
        // Slit eyes of a calm figure are painted once, over the dark, by DrawEyes.
        eyesOut |= rig.Markers.SlitEyes && PhaseOf(overlays, rig) == RigPhase.Calm;
        if (!eyesOut && (overlays & (RigOverlay.NightGlow | RigOverlay.HostileEyes)) != 0)
        {
            if (rig.Markers.SlitEyes)
            {
                DrawSlitEyes(batch, rig, in head, origin, sx, sy, view, 1f, alpha, GlowOf(rig, overlays));
            }
            else
            {
                DrawNightEyes(batch, rig, in head, origin, sx, sy, view, time, alpha, GlowOf(rig, overlays));
            }
        }

        bool low = batch.MinLineThickness <= 0f;
        bool still = low || (overlays & RigOverlay.Still) != 0;
        Vector2 anchor = RigRankLook.MarkAnchor(rig.Markers.Crown, rig.DrawnTop);
        switch (RigRankLook.HeadMark(overlays, low))
        {
            case RigHeadMark.Shards:
                DrawShards(batch, rig, in head, anchor + new Vector2(0f, RigRankLook.ShardBob(time, still)), origin, sx, sy, view, alpha);
                break;
            case RigHeadMark.Horns:
                DrawHorns(batch, rig, in head, anchor, origin, sx, sy, view, alpha);
                break;
            case RigHeadMark.Crown:
                DrawEliteCrown(batch, rig, in head, anchor, origin, sx, sy, still ? 0f : MathF.Sin(time * 3f) * 0.35f, view, alpha);
                break;
            case RigHeadMark.None:
            default:
                break;
        }
    }

    /// <summary>Paints the eyes alone, over whatever lies on the figure.</summary>
    internal static void DrawEyes(
        GeometryBatch batch, CompiledVectorRig rig, ReadOnlySpan<BonePose> bones, Vector2 origin, float sx, float sy, RigView view, float time, byte alpha, bool wanders)
    {
        ref readonly BonePose head = ref bones[(int)VectorBoneId.Head];
        if (rig.Markers.SlitEyes)
        {
            SlitBlink blink = wanders ? SlitBlink.At(time) : SlitBlink.Open;
            DrawSlitEyes(batch, rig, in head, origin + (blink.Shift * new Vector2(sx, sy)), sx, sy, view, blink.Share, alpha, rig.Markers.EyeGlow);
            return;
        }

        DrawNightEyes(batch, rig, in head, origin, sx, sy, view, time, alpha, rig.Markers.EyeGlow);
    }

    // Two narrow slits of one pale colour: no ring, no pupil, no glow.
    private static void DrawSlitEyes(
        GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, RigView view, float open, byte alpha, ColorRgba glow)
    {
        ReadOnlySpan<Vector2> eyes = rig.Markers.EyesFor(view == RigView.Side, view == RigView.Back);
        if (eyes.IsEmpty || open <= 0.05f)
        {
            return;
        }

        ShapePlacement at = new(rig.GetBonePivot(VectorBoneId.Head, view), in head, origin, sx, sy);
        float unit = MathF.Abs(sy);
        float half = MathF.Max(1.6f, 1.15f * unit);
        float rise = MathF.Max(0.55f, 0.36f * unit) * open;
        ColorRgba colour = Fade(new ColorRgba(glow.R, glow.G, glow.B, 245), alpha);
        Span<Vector2> slit = stackalloc Vector2[6];
        for (int i = 0; i < eyes.Length; i++)
        {
            Vector2 p = at.Place(eyes[i]);
            slit[0] = p + new Vector2(-half, 0f);
            slit[1] = p + new Vector2(-half * 0.6f, -rise);
            slit[2] = p + new Vector2(half * 0.6f, -rise);
            slit[3] = p + new Vector2(half, 0f);
            slit[4] = p + new Vector2(half * 0.6f, rise);
            slit[5] = p + new Vector2(-half * 0.6f, rise);
            batch.FillConvexPolygon(slit, colour);
        }
    }

    /// <summary>
    /// Paints the flames of a rage between the ground shadow and the figure: square tongues standing on the ground line in
    /// three clusters, a row of art pixels at a time. The Low preset has no pixel target and shows none.
    /// </summary>
    internal static void DrawFlames(GeometryBatch batch, CompiledVectorRig rig, Vector2 origin, float sx, bool isSide, float time, byte alpha, RigOverlay overlays)
    {
        if (!RageFlames.Burns(overlays, batch.MinLineThickness <= 0f))
        {
            return;
        }

        int frame = RageFlames.FrameAt(time, (overlays & RigOverlay.Still) != 0);
        float px = batch.MinLineThickness;
        Vector4 bounds = isSide ? rig.SidePortraitBounds : rig.SouthPortraitBounds;
        float reach = (bounds.Z - bounds.X) * 0.45f * MathF.Abs(sx); // the side clusters peek out beside the figure
        float ground = MathF.Floor((origin.Y / px) + 1f) * px;
        ColorRgba edge = Fade(s_flameEdge, alpha);
        ColorRgba flame = Fade(s_flame, alpha);
        ColorRgba core = Fade(s_flameCore, alpha);
        for (int i = 0; i < RageFlames.Count; i++)
        {
            FlameTongue tongue = RageFlames.Tongue(i, frame);
            float left = MathF.Floor(((origin.X + (tongue.Cluster * reach)) / px) + tongue.Offset) * px;
            for (int row = 0; row < tongue.Height; row++)
            {
                int width = RageFlames.RowWidth(in tongue, row);
                float x = left + ((tongue.Width - width) / 2 * px);
                float y = ground - ((row + 1) * px);
                batch.FillRectangle(new RectangleF(x, y, width * px, px), edge);
                if (width > 2)
                {
                    batch.FillRectangle(new RectangleF(x + px, y, (width - 2) * px, px), row * 3 < tongue.Height ? core : flame);
                }
                else if (row < tongue.Height - 1)
                {
                    batch.FillRectangle(new RectangleF(x, y, px, px), flame);
                }
            }
        }
    }

    private static ColorRgba GlowOf(CompiledVectorRig rig, RigOverlay overlays) =>
        rig.ArtFor(PhaseOf(overlays, rig))?.EyeGlow ?? rig.Markers.EyeGlow;

    // Night overlays are painted geometry on the rig only: they never register scene lights.
    private static void DrawNightAura(GeometryBatch batch, CompiledVectorRig rig, in BonePose body, Vector2 origin, float sx, float sy, RigView view, float time, byte alpha, ColorRgba glow)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Body, view);
        Vector2 center = new ShapePlacement(pivot, in body, origin, sx, sy).Place(pivot);
        float unit = MathF.Abs(sy);
        float pulse = 0.85f + (0.15f * MathF.Sin(time * 2.4f));
        batch.FillCircle(center, rig.DesignHeight * 0.36f * unit * pulse, Fade(new ColorRgba(glow.R, glow.G, glow.B, 22), alpha), 20);
        batch.DrawCircle(center, rig.DesignHeight * 0.40f * unit * pulse, Fade(new ColorRgba(glow.R, glow.G, glow.B, 55), alpha), 20, MathF.Max(1f, unit * 0.35f));
    }

    private static void DrawNightEyes(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, RigView view, float time, byte alpha, ColorRgba glow)
    {
        ReadOnlySpan<Vector2> eyes = rig.Markers.EyesFor(view == RigView.Side, view == RigView.Back);
        if (eyes.IsEmpty)
        {
            return;
        }

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head, view);
        ShapePlacement at = new(pivot, in head, origin, sx, sy);
        float unit = MathF.Abs(sy);
        for (int i = 0; i < eyes.Length; i++)
        {
            Vector2 p = at.Place(eyes[i]);
            float flicker = 0.8f + (0.2f * MathF.Sin((time * 7f) + (i * 1.7f)));
            batch.FillCircle(p, MathF.Max(2f, 2.1f * unit) * flicker, Fade(new ColorRgba(glow.R, glow.G, glow.B, (byte)(85 * flicker)), alpha), 12);
            batch.FillCircle(p, MathF.Max(1.1f, 0.85f * unit), Fade(new ColorRgba(glow.R, glow.G, glow.B, 245), alpha), 10);
            batch.FillCircle(p, MathF.Max(0.6f, 0.38f * unit), Fade(new ColorRgba(255, 250, 235, 255), alpha), 8);
        }
    }

    private static void DrawHorns(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 anchor, Vector2 origin, float sx, float sy, RigView view, byte alpha)
    {
        ShapePlacement at = new(rig.GetBonePivot(VectorBoneId.Head, view), in head, origin, sx, sy);
        Vector2 P(float dx, float dy) => at.Place(anchor + new Vector2(dx, dy));

        ColorRgba fill = Fade(s_horn, alpha);
        ColorRgba ink = Fade(RigInk.Outline, alpha);
        float stroke = MathF.Max(1f, MathF.Abs(sy) * 0.5f);
        Span<Vector2> horn = stackalloc Vector2[4];
        for (int side = -1; side <= 1; side += 2)
        {
            horn[0] = P(side * 2f, 1f);
            horn[1] = P(side * 4.8f, 0f);
            horn[2] = P(side * 6f, -4f);
            horn[3] = P(side * 3.6f, -2f);
            batch.FillConvexPolygon(horn, fill);
            for (int i = 0; i < horn.Length; i++)
            {
                batch.DrawLine(horn[i], horn[(i + 1) % horn.Length], ink, stroke);
            }
        }
    }

    private static void DrawShards(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 anchor, Vector2 origin, float sx, float sy, RigView view, byte alpha)
    {
        ShapePlacement at = new(rig.GetBonePivot(VectorBoneId.Head, view), in head, origin, sx, sy);
        Vector2 P(float dx, float dy) => at.Place(anchor + new Vector2(dx, dy));

        ColorRgba fill = Fade(RigRankLook.MythicInk, alpha);
        ColorRgba light = Fade(s_shardLight, alpha);
        ColorRgba ink = Fade(RigInk.Outline, alpha);
        float stroke = MathF.Max(1f, MathF.Abs(sy) * 0.5f);
        Span<Vector2> shard = stackalloc Vector2[4];
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 6f;
            float y = i == 0 ? -5f : -2f;
            shard[0] = P(x, y - 3f);
            shard[1] = P(x + 1.8f, y);
            shard[2] = P(x, y + 2.4f);
            shard[3] = P(x - 1.8f, y);
            batch.FillConvexPolygon(shard, fill);
            batch.FillTriangle(shard[0], shard[3], P(x, y), light);
            for (int k = 0; k < shard.Length; k++)
            {
                batch.DrawLine(shard[k], shard[(k + 1) % shard.Length], ink, stroke);
            }
        }
    }

    private static void DrawEliteCrown(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 anchor, Vector2 origin, float sx, float sy, float bob, RigView view, byte alpha)
    {
        ShapePlacement at = new(rig.GetBonePivot(VectorBoneId.Head, view), in head, origin, sx, sy);
        Vector2 a = anchor + new Vector2(0f, -1.6f + bob);
        ColorRgba gold = Fade(new ColorRgba(250, 204, 21, 255), alpha);
        ColorRgba goldDark = Fade(new ColorRgba(161, 98, 7, 255), alpha);
        ColorRgba outline = Fade(new ColorRgba(66, 32, 6, 255), alpha);

        Vector2 P(float dx, float dy) => at.Place(a + new Vector2(dx, dy));

        Span<Vector2> band = [P(-3.2f, 0f), P(3.2f, 0f), P(3.2f, -1.4f), P(-3.2f, -1.4f)];
        batch.FillConvexPolygon(band, goldDark);
        batch.FillTriangle(P(-3.2f, -1.4f), P(-2.1f, -4.4f), P(-1.0f, -1.4f), gold);
        batch.FillTriangle(P(-1.1f, -1.4f), P(0f, -5.4f), P(1.1f, -1.4f), gold);
        batch.FillTriangle(P(1.0f, -1.4f), P(2.1f, -4.4f), P(3.2f, -1.4f), gold);
        float t = MathF.Max(1f, MathF.Abs(sy) * 0.3f);
        batch.DrawLine(P(-3.2f, 0f), P(3.2f, 0f), outline, t);
        batch.DrawLine(P(-3.2f, 0f), P(-2.1f, -4.4f), outline, t);
        batch.DrawLine(P(3.2f, 0f), P(2.1f, -4.4f), outline, t);
        batch.DrawLine(P(-1.1f, -1.4f), P(0f, -5.4f), outline, t);
        batch.DrawLine(P(1.1f, -1.4f), P(0f, -5.4f), outline, t);
        batch.FillCircle(P(0f, -0.7f), MathF.Max(1f, 0.55f * MathF.Abs(sy)), Fade(new ColorRgba(239, 68, 68, 255), alpha), 8);
    }

    /// <summary>Scales a colour's alpha by <paramref name="alpha"/>; returns the colour untouched at 255.</summary>
    private static ColorRgba Fade(ColorRgba color, byte alpha) =>
        alpha == 255 ? color : new ColorRgba(color.R, color.G, color.B, (byte)(color.A * alpha / 255));
}

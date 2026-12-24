// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Rendering;

/// <summary>
/// What rank, rage and night add to a monster rig: the rank ink of its outline, the mark above its head, glowing eyes and
/// the flames of a rage. Painted geometry only: never a scene light.
/// </summary>
internal static class RigOverlayPainter
{
    private const int Flames = 10;
    private const float FlameFrameSeconds = 0.09f;
    private const float RankInkShare = 0.6f;
    private const float ShardPeriodSeconds = 1.2f;
    private const float ShardBob = 0.6f;

    private static readonly ColorRgba s_veteranInk = new(30, 78, 122, 255);
    private static readonly ColorRgba s_eliteInk = new(183, 121, 31, 255);
    private static readonly ColorRgba s_championInk = new(126, 63, 208, 255);
    private static readonly ColorRgba s_mythicInk = new(192, 38, 75, 255);
    private static readonly ColorRgba s_horn = new(192, 132, 252, 255);
    private static readonly ColorRgba s_shardLight = new(255, 138, 166, 255);
    private static readonly ColorRgba s_flame = new(255, 59, 48, 255);
    private static readonly ColorRgba s_flameCore = new(255, 213, 160, 255);

    /// <summary>Gets whether a rank is worn on the head, so nothing else (an event hat) may sit there.</summary>
    internal static bool IsRankMarked(MonsterRank rank) => rank >= MonsterRank.Elite;

    /// <summary>Gets the overlays a monster of <paramref name="rank"/> wears; <paramref name="eliteRig"/> is the art catalog's mark.</summary>
    internal static RigOverlay RankOverlays(MonsterRank rank, bool eliteRig)
    {
        RigOverlay crown = eliteRig ? RigOverlay.EliteCrown : RigOverlay.None;
        return rank switch
        {
            MonsterRank.Veteran => crown | RigOverlay.Veteran,
            MonsterRank.Elite => RigOverlay.EliteCrown | RigOverlay.Elite,
            MonsterRank.Champion => crown | RigOverlay.Champion,
            MonsterRank.Mythic => crown | RigOverlay.Mythic,
            MonsterRank.Boss => RigOverlay.EliteCrown,
            MonsterRank.Normal or _ => crown,
        };
    }

    /// <summary>Gets the phase the overlays ask for.</summary>
    internal static RigPhase PhaseOf(RigOverlay overlays) =>
        (overlays & RigOverlay.Rage) != 0 ? RigPhase.Rage
        : (overlays & RigOverlay.BossPhaseTwo) != 0 ? RigPhase.Second
        : RigPhase.Calm;

    /// <summary>Gets an outline colour with the rank ink mixed in; the colour as it is for unranked rigs.</summary>
    internal static ColorRgba InkOutline(ColorRgba outline, RigOverlay overlays)
    {
        ColorRgba ink = (overlays & RigOverlay.Mythic) != 0 ? s_mythicInk
            : (overlays & RigOverlay.Champion) != 0 ? s_championInk
            : (overlays & RigOverlay.Elite) != 0 ? s_eliteInk
            : (overlays & RigOverlay.Veteran) != 0 ? s_veteranInk
            : default;
        return ink.A == 0
            ? outline
            : new ColorRgba(Mix(outline.R, ink.R), Mix(outline.G, ink.G), Mix(outline.B, ink.B), outline.A);

        static byte Mix(byte from, byte to) => (byte)MathF.Round(from + ((to - from) * RankInkShare));
    }

    /// <summary>Paints what lies behind the body: the flames of a rage and the night aura.</summary>
    internal static void DrawBehind(
        GeometryBatch batch,
        CompiledVectorRig rig,
        ReadOnlySpan<BonePose> bones,
        Vector2 origin,
        float sx,
        float sy,
        bool isSide,
        float time,
        byte alpha,
        RigOverlay overlays)
    {
        // The Low preset has no pixel target and shows a rage by palette and outline only.
        if ((overlays & RigOverlay.Rage) != 0 && batch.MinLineThickness > 0f)
        {
            DrawFlames(batch, rig, origin, sx, isSide, (overlays & RigOverlay.Still) != 0 ? 0f : time, alpha);
        }

        if ((overlays & RigOverlay.NightGlow) != 0)
        {
            DrawNightAura(batch, rig, in bones[(int)VectorBoneId.Body], origin, sx, sy, time, alpha, GlowOf(rig, overlays));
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
        bool isSide,
        bool isNorth,
        float time,
        byte alpha,
        RigOverlay overlays)
    {
        ref readonly BonePose head = ref bones[(int)VectorBoneId.Head];
        if ((overlays & (RigOverlay.NightGlow | RigOverlay.HostileEyes)) != 0)
        {
            DrawNightEyes(batch, rig, in head, origin, sx, sy, isSide, isNorth, time, alpha, GlowOf(rig, overlays));
        }

        bool moves = batch.MinLineThickness > 0f && (overlays & RigOverlay.Still) == 0;
        if ((overlays & RigOverlay.Mythic) != 0)
        {
            float bob = moves ? MathF.Sin(time * MathF.Tau / ShardPeriodSeconds) * ShardBob : 0f;
            DrawShards(batch, rig, in head, origin, sx, sy, bob, alpha);
        }
        else if ((overlays & RigOverlay.Champion) != 0)
        {
            DrawHorns(batch, rig, in head, origin, sx, sy, alpha);
        }
        else if ((overlays & RigOverlay.EliteCrown) != 0)
        {
            DrawEliteCrown(batch, rig, in head, origin, sx, sy, moves ? MathF.Sin(time * 3f) * 0.35f : 0f, alpha);
        }
    }

    private static ColorRgba GlowOf(CompiledVectorRig rig, RigOverlay overlays) =>
        rig.ArtFor(PhaseOf(overlays))?.EyeGlow ?? rig.Markers.EyeGlow;

    // Ten square tongues of 2 to 6 art pixels on the back half of the ground ellipse, redrawn every 90 ms in 3 frames.
    private static void DrawFlames(GeometryBatch batch, CompiledVectorRig rig, Vector2 origin, float sx, bool isSide, float time, byte alpha)
    {
        float px = batch.MinLineThickness;
        Vector4 bounds = isSide ? rig.SidePortraitBounds : rig.SouthPortraitBounds;
        float radius = (bounds.Z - bounds.X) * 0.575f * MathF.Abs(sx); // a little wider than the figure, so they show
        int frame = (int)(time / FlameFrameSeconds) % 3;
        ColorRgba flame = Fade(s_flame, alpha);
        ColorRgba core = Fade(s_flameCore, alpha);
        for (int i = 0; i < Flames; i++)
        {
            float angle = MathF.PI * (i + 0.5f) / Flames;
            float x = MathF.Floor((origin.X + (MathF.Cos(angle) * radius)) / px) * px;
            float y = MathF.Floor((origin.Y - (MathF.Sin(angle) * radius * 0.3f)) / px) * px;
            int height = 2 + (((i * 3) + (frame * 2)) % 5);
            batch.FillRectangle(new RectangleF(x - px, y - (height * px), px * 3f, height * px), flame);
            batch.FillRectangle(new RectangleF(x, y - (height / 2 * px), px, height / 2 * px), core);
        }
    }

    // Night overlays are painted geometry on the rig only: they never register scene lights.
    private static void DrawNightAura(GeometryBatch batch, CompiledVectorRig rig, in BonePose body, Vector2 origin, float sx, float sy, float time, byte alpha, ColorRgba glow)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Body);
        Vector2 center = RigSpace.Transform(pivot, pivot, in body, origin, sx, sy, 1f, 0f);
        float unit = MathF.Abs(sy);
        float pulse = 0.85f + (0.15f * MathF.Sin(time * 2.4f));
        batch.FillCircle(center, rig.DesignHeight * 0.36f * unit * pulse, Fade(new ColorRgba(glow.R, glow.G, glow.B, 22), alpha), 20);
        batch.DrawCircle(center, rig.DesignHeight * 0.40f * unit * pulse, Fade(new ColorRgba(glow.R, glow.G, glow.B, 55), alpha), 20, MathF.Max(1f, unit * 0.35f));
    }

    private static void DrawNightEyes(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, bool isSide, bool isNorth, float time, byte alpha, ColorRgba glow)
    {
        ReadOnlySpan<Vector2> eyes = rig.Markers.EyesFor(isSide, isNorth);
        if (eyes.IsEmpty)
        {
            return;
        }

        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head);
        float cos = MathF.Cos(head.RotRad);
        float sin = MathF.Sin(head.RotRad);
        float unit = MathF.Abs(sy);
        for (int i = 0; i < eyes.Length; i++)
        {
            Vector2 p = RigSpace.Transform(eyes[i], pivot, in head, origin, sx, sy, cos, sin);
            float flicker = 0.8f + (0.2f * MathF.Sin((time * 7f) + (i * 1.7f)));
            batch.FillCircle(p, MathF.Max(2f, 2.1f * unit) * flicker, Fade(new ColorRgba(glow.R, glow.G, glow.B, (byte)(85 * flicker)), alpha), 12);
            batch.FillCircle(p, MathF.Max(1.1f, 0.85f * unit), Fade(new ColorRgba(glow.R, glow.G, glow.B, 245), alpha), 10);
            batch.FillCircle(p, MathF.Max(0.6f, 0.38f * unit), Fade(new ColorRgba(255, 250, 235, 255), alpha), 8);
        }
    }

    private static void DrawHorns(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head);
        Vector2 anchor = rig.Markers.Crown;
        BonePose pose = head;
        float cos = MathF.Cos(head.RotRad);
        float sin = MathF.Sin(head.RotRad);
        Vector2 P(float dx, float dy) => RigSpace.Transform(anchor + new Vector2(dx, dy), pivot, in pose, origin, sx, sy, cos, sin);

        ColorRgba fill = Fade(s_horn, alpha);
        ColorRgba ink = Fade(RigSpace.Outline, alpha);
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

    private static void DrawShards(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, float bob, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head);
        Vector2 anchor = rig.Markers.Crown + new Vector2(0f, bob);
        BonePose pose = head;
        float cos = MathF.Cos(head.RotRad);
        float sin = MathF.Sin(head.RotRad);
        Vector2 P(float dx, float dy) => RigSpace.Transform(anchor + new Vector2(dx, dy), pivot, in pose, origin, sx, sy, cos, sin);

        ColorRgba fill = Fade(s_mythicInk, alpha);
        ColorRgba light = Fade(s_shardLight, alpha);
        ColorRgba ink = Fade(RigSpace.Outline, alpha);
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

    private static void DrawEliteCrown(GeometryBatch batch, CompiledVectorRig rig, in BonePose head, Vector2 origin, float sx, float sy, float bob, byte alpha)
    {
        Vector2 pivot = rig.GetBonePivot(VectorBoneId.Head);
        float cos = MathF.Cos(head.RotRad);
        float sin = MathF.Sin(head.RotRad);
        Vector2 a = rig.Markers.Crown + new Vector2(0f, -1.6f + bob);
        ColorRgba gold = Fade(new ColorRgba(250, 204, 21, 255), alpha);
        ColorRgba goldDark = Fade(new ColorRgba(161, 98, 7, 255), alpha);
        ColorRgba outline = Fade(new ColorRgba(66, 32, 6, 255), alpha);

        BonePose headPose = head;
        Vector2 P(float dx, float dy) => RigSpace.Transform(a + new Vector2(dx, dy), pivot, in headPose, origin, sx, sy, cos, sin);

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

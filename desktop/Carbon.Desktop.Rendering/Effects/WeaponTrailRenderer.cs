// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects.Sheets;
using Carbon.Desktop.Rendering.Effects.Skills;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Compiled;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Characters.Equipment;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.Effects;

/// <summary>
/// Weapon trail (<c>docs/art/combat-animation.md</c> §3.5): a pixel ribbon along the path the weapon tip actually travels,
/// drawn only through the strike. The path is sampled from the same pose functions that draw the rig and the held
/// item, at fixed steps between the start of the strike and now, so it needs no per-frame history, matches any frame
/// rate and allocates nothing. Bare hands draw a speed wedge and a star at the knuckles.
/// </summary>
public static class WeaponTrailRenderer
{
    /// <summary>Path samples per trail.</summary>
    public const int Samples = 18;

    /// <summary>Path samples per trail on Low.</summary>
    public const int LowSamples = 10;

    /// <summary>Seconds the trail takes to break into dashes after the active window.</summary>
    public const float FadeSeconds = 0.09f;

    /// <summary>Seconds the star at the knuckles of a punch shows, from contact.</summary>
    public const float StarSeconds = 0.066f;

    /// <summary>Share of the anticipation, before contact, that the trail starts in (the strike leaves the cocked pose then).</summary>
    public const float LeadShareOfAnticipation = 0.15f;

    /// <summary>Share of the way from grip to tip at which the trail begins.</summary>
    private const float InnerShare = 0.22f;

    /// <summary>An axe or pickaxe swings a trail this much thicker.</summary>
    private const float OverheadThickness = 1.5f;

    private const float WedgeLength = 14f;
    private const int Levels = 4;

    /// <summary>
    /// Gets the normalized clip span the trail covers at <paramref name="progress"/> and its opacity (0 = no trail).
    /// </summary>
    /// <param name="timing">Attack timing.</param>
    /// <param name="progress">Normalized clip time.</param>
    /// <param name="tail">Oldest sampled clip time.</param>
    /// <param name="head">Newest sampled clip time.</param>
    /// <returns>Opacity in <c>0..1</c>.</returns>
    public static float Window(in HeroAttackTiming timing, float progress, out float tail, out float head)
    {
        tail = 0f;
        head = 0f;
        if (timing.Total <= 0f)
        {
            return 0f;
        }

        float start = timing.ContactFraction * (1f - LeadShareOfAnticipation);
        float end = timing.ActiveEndFraction;
        float fade = FadeSeconds / timing.Total;
        if (progress <= start || progress >= end + fade)
        {
            return 0f;
        }

        head = MathF.Min(progress, end);
        if (progress <= end)
        {
            tail = start;
            return 1f;
        }

        // After the strike the tail catches up with the head while the ribbon fades.
        float k = (progress - end) / fade;
        tail = start + ((end - start) * k);
        return 1f - k;
    }

    /// <summary>Draws the trail of <paramref name="action"/> for a hero drawn at <paramref name="footPos"/> (before the attack lean).</summary>
    /// <param name="batch">Geometry batch.</param>
    /// <param name="rig">Hero rig.</param>
    /// <param name="item">Held item art, or <see langword="null"/> for bare hands.</param>
    /// <param name="footPos">Foot position without the attack lean.</param>
    /// <param name="dir8">Facing.</param>
    /// <param name="action">Active attack.</param>
    /// <param name="upgradeLevel">Enhancement level of the held item (+1..+5 gold edge, +6 and up cyan, like the forge sheen).</param>
    public static void Draw(
        GeometryBatch batch,
        CompiledVectorRig rig,
        CompiledItemVectorArt? item,
        Vector2 footPos,
        Direction8 dir8,
        in ActionState action,
        byte upgradeLevel)
    {
        ArgumentNullException.ThrowIfNull(batch);
        PixelSurface surface = new(batch);
        Paint(ref surface, rig, item, footPos, dir8, in action, upgradeLevel);
    }

    /// <summary>Paints the trail onto <paramref name="surface"/>.</summary>
    internal static void Paint(
        ref PixelSurface surface,
        CompiledVectorRig rig,
        CompiledItemVectorArt? item,
        Vector2 footPos,
        Direction8 dir8,
        in ActionState action,
        byte upgradeLevel)
    {
        int count = (surface.IsLow ? LowSamples : Samples) + 1;
        Span<Vector2> inner = stackalloc Vector2[count];
        Span<Vector2> outer = stackalloc Vector2[count];
        float opacity = SamplePath(rig, item, footPos, dir8, in action, inner, outer, out CompiledItemVectorArt? weapon);
        if (opacity <= 0.01f)
        {
            return;
        }

        HeroAttackStyle style = HeroAttackTiming.StyleOf(action.Kind, action.ComboStep);
        if (weapon is null)
        {
            PaintPunch(ref surface, outer, in action, HeroAttackTiming.For(style), opacity);
            return;
        }

        PaintRibbon(ref surface, inner, outer, TrailColours(weapon, upgradeLevel), style == HeroAttackStyle.Overhead, 1f - opacity);
    }

    /// <summary>
    /// Samples the trail path: one point for every entry of <paramref name="outer"/>, from oldest to newest, where it is the
    /// weapon tip (the knuckles for bare hands) and <paramref name="inner"/> a point along the blade.
    /// </summary>
    /// <param name="rig">Hero rig.</param>
    /// <param name="item">Held item art, or <see langword="null"/> for bare hands.</param>
    /// <param name="footPos">Foot position without the attack lean.</param>
    /// <param name="dir8">Facing.</param>
    /// <param name="action">Active attack.</param>
    /// <param name="inner">Receives the inner edge (as long as <paramref name="outer"/>).</param>
    /// <param name="outer">Receives the tip path (at least two points).</param>
    /// <param name="weapon">The item the ribbon follows, or <see langword="null"/> for a fist streak.</param>
    /// <returns>Trail opacity; 0 when there is no trail this frame (and the spans are untouched).</returns>
    public static float SamplePath(
        CompiledVectorRig rig,
        CompiledItemVectorArt? item,
        Vector2 footPos,
        Direction8 dir8,
        in ActionState action,
        Span<Vector2> inner,
        Span<Vector2> outer,
        out CompiledItemVectorArt? weapon)
    {
        ArgumentNullException.ThrowIfNull(rig);
        weapon = null;
        HeroAttackStyle style = action.IsActive ? HeroAttackTiming.StyleOf(action.Kind, action.ComboStep) : HeroAttackStyle.None;
        if (style is HeroAttackStyle.None or HeroAttackStyle.BowShot || HeroAttackPose.ClipName(style, action.Kind) is not string clip)
        {
            return 0f;
        }

        HeroAttackTiming timing = HeroAttackTiming.For(style);
        float opacity = Window(in timing, action.Progress, out float tail, out float head);
        if (opacity <= 0.01f || head <= tail)
        {
            return 0f;
        }

        weapon = style is HeroAttackStyle.Jab or HeroAttackStyle.Hook ? null : item;
        float uniformScale = rig.WorldHeight / rig.DesignHeight;
        bool mirrorX = VectorRigRenderer.IsMirrored(dir8);
        Span<BonePose> bones = stackalloc BonePose[(int)VectorBoneId.Count];
        RigView view = RigPoser.ViewOf(dir8 == Direction8.North, dir8 is not (Direction8.North or Direction8.South));
        int last = outer.Length - 1;
        for (int i = 0; i <= last; i++)
        {
            float t = tail + ((head - tail) * i / last);
            ActionState at = action with { RemainingSeconds = action.DurationSeconds * (1f - t) };
            Vector2 foot = footPos + LeanOffset(in at, in timing, t);
            rig.EvaluatePose(clip, "idle", t, isNormalized: true, bones);
            float restWeight = RigPoser.Pose(rig, bones, view, clip, item, in at, 0f);
            if (weapon is null)
            {
                Vector2 hand = EquippedItemPose.Hand(rig, foot, dir8, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront]);
                inner[i] = hand;
                outer[i] = hand;
            }
            else
            {
                HeldItemPose held = EquippedItemPose.Compute(rig, weapon, foot, dir8, uniformScale, mirrorX, in bones[(int)VectorBoneId.ArmFront], in at, 0f, restWeight);
                outer[i] = held.ToWorld(weapon.TipPoint);
                inner[i] = held.ToWorld(Vector2.Lerp(weapon.GripPoint, weapon.TipPoint, InnerShare));
            }
        }

        return opacity;
    }

    /// <summary>Gets the ribbon body and edge colours for a held item: its accent, with a white edge or the forge colour.</summary>
    /// <param name="item">Held item art.</param>
    /// <param name="upgradeLevel">Enhancement level.</param>
    /// <returns>Body and edge colours.</returns>
    public static (ColorRgba Body, ColorRgba Edge) TrailColours(CompiledItemVectorArt item, byte upgradeLevel)
    {
        ArgumentNullException.ThrowIfNull(item);
        ColorRgba edge = upgradeLevel >= 6
            ? new ColorRgba(34, 211, 238, 240)
            : upgradeLevel > 0 ? new ColorRgba(250, 204, 21, 240) : new ColorRgba(255, 255, 255, 240);
        return (item.AccentColor.WithAlpha(190), edge);
    }

    private static Vector2 LeanOffset(in ActionState at, in HeroAttackTiming timing, float t)
    {
        Vector2 aim = at.AimDirection;
        return aim.LengthSquared() > 1e-4f ? Vector2.Normalize(aim) * timing.LeanAt(t) : Vector2.Zero;
    }

    // Three bands across the ribbon (two on Low) and four steps of alpha along it; the tail ends in one block.
    internal static void PaintRibbon(
        ref PixelSurface surface,
        ReadOnlySpan<Vector2> inner,
        ReadOnlySpan<Vector2> outer,
        (ColorRgba Body, ColorRgba Edge) colours,
        bool overhead,
        float broken)
    {
        int bands = surface.IsLow ? 2 : 3;
        ColorRgba deep = new((byte)(colours.Body.R * 0.55f), (byte)(colours.Body.G * 0.55f), (byte)(colours.Body.B * 0.55f), 100);
        Span<ColorRgba> inks = stackalloc ColorRgba[3 * Levels];
        for (int level = 0; level < Levels; level++)
        {
            float share = level / (float)(Levels - 1);
            share = 0.34f + (0.66f * share);
            inks[level] = colours.Edge.WithAlpha((byte)(colours.Edge.A * share));
            inks[Levels + level] = colours.Body.WithAlpha((byte)(colours.Body.A * share));
            inks[(2 * Levels) + level] = deep.WithAlpha((byte)(deep.A * share));
        }

        Vector2 low = outer[0];
        Vector2 high = outer[0];
        float thickness = overhead ? OverheadThickness : 1f;
        for (int i = 0; i < outer.Length; i++)
        {
            Vector2 deepest = Vector2.Lerp(outer[i], inner[i], thickness);
            low = Vector2.Min(low, Vector2.Min(outer[i], deepest));
            high = Vector2.Max(high, Vector2.Max(outer[i], deepest));
        }

        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        Vector2 pad = new(surface.Cell * 2f, surface.Cell * 2f);
        PixelShapes shapes = new(grid, surface.Cell, (low + high) * 0.5f, ((high - low) * 0.5f) + pad);
        int last = outer.Length - 1;
        float travelled = 0f;
        for (int i = 1; i <= last; i++)
        {
            // The width falls away towards the tail, where one block is left; the alpha falls evenly.
            float from = MathF.Sqrt((i - 1) / (float)last);
            float to = MathF.Sqrt(i / (float)last);
            int level = Math.Min(Levels - 1, (int)(i / (float)last * Levels));

            // After the strike the ribbon breaks into dashes two blocks long, with ever wider gaps. A sample can be longer
            // than a dash, so it is cut into pieces of a block.
            float length = Vector2.Distance(outer[i - 1], outer[i]);
            int pieces = broken > 0f ? Math.Max(1, (int)MathF.Ceiling(length / shapes.Block)) : 1;
            for (int piece = 0; piece < pieces; piece++)
            {
                float near = piece / (float)pieces;
                float far = (piece + 1) / (float)pieces;
                if (broken > 0f && (int)((travelled + (length * near)) / (shapes.Block * 2f)) % (broken < 0.5f ? 2 : 3) != 0)
                {
                    continue;
                }

                PaintBands(
                    ref shapes,
                    (Vector2.Lerp(outer[i - 1], outer[i], near), Vector2.Lerp(inner[i - 1], inner[i], near), float.Lerp(from, to, near)),
                    (Vector2.Lerp(outer[i - 1], outer[i], far), Vector2.Lerp(inner[i - 1], inner[i], far), float.Lerp(from, to, far)),
                    thickness,
                    bands,
                    level);
            }

            travelled += length;

            if (broken <= 0f && Vector2.Distance(outer[i], inner[i]) * to * thickness < shapes.Block * 2f)
            {
                shapes.Line(outer[i - 1], outer[i], shapes.Block, shapes.Block, (byte)(level + 1));
            }
        }

        shapes.Flush(ref surface, inks);
    }

    // The bands between two cuts across the ribbon, each given as its tip, its inner point and its share of the width.
    private static void PaintBands(
        ref PixelShapes shapes,
        (Vector2 Tip, Vector2 Inner, float Width) from,
        (Vector2 Tip, Vector2 Inner, float Width) to,
        float thickness,
        int bands,
        int level)
    {
        for (int band = bands - 1; band >= 0; band--)
        {
            (float near, float far) = BandEdges(band, bands);
            Vector2 a = Vector2.Lerp(from.Tip, from.Inner, near * from.Width * thickness);
            Vector2 b = Vector2.Lerp(to.Tip, to.Inner, near * to.Width * thickness);
            Vector2 c = Vector2.Lerp(to.Tip, to.Inner, far * to.Width * thickness);
            Vector2 d = Vector2.Lerp(from.Tip, from.Inner, far * from.Width * thickness);
            byte ink = (byte)((band * Levels) + level + 1);
            shapes.Triangle(a, b, c, ink);
            shapes.Triangle(a, c, d, ink);
        }
    }

    // Where a band lies across the blade, from the tip (0) inwards (1): the edge, the accent and the deep accent.
    private static (float Near, float Far) BandEdges(int band, int bands) => band switch
    {
        0 => (0f, bands == 2 ? 0.4f : 0.25f),
        1 => bands == 2 ? (0.4f, 1f) : (0.25f, 0.6f),
        _ => (0.6f, 1f),
    };

    private static void PaintPunch(
        ref PixelSurface surface,
        ReadOnlySpan<Vector2> path,
        in ActionState action,
        in HeroAttackTiming timing,
        float opacity)
    {
        Vector2 knuckle = path[^1];
        Vector2 travel = knuckle - path[path.Length / 2];
        Vector2 way = travel.LengthSquared() > 1f ? Vector2.Normalize(travel)
            : action.AimDirection.LengthSquared() > 1e-4f ? Vector2.Normalize(action.AimDirection) : Vector2.UnitX;
        Vector2 side = new(-way.Y, way.X);
        ReadOnlySpan<ColorRgba> inks = [new ColorRgba(148, 163, 184, 150), new ColorRgba(226, 232, 240, 210), new ColorRgba(255, 255, 255, 240)];
        Span<byte> grid = stackalloc byte[PixelShapes.GridBytes];
        PixelShapes shapes = new(grid, surface.Cell, knuckle - (way * 5f), new Vector2(22f, 22f));
        float block = shapes.Block;
        Vector2 tail = knuckle - (way * WedgeLength);
        shapes.Triangle(tail, knuckle + (side * 6f), knuckle - (side * 6f), 1);
        shapes.Triangle(tail + (way * 4f), knuckle + (side * 2.5f), knuckle - (side * 2.5f), 2);
        float sinceContact = (action.Progress * timing.Total) - timing.Anticipation;
        if (sinceContact >= 0f && sinceContact < StarSeconds)
        {
            Vector2 centre = knuckle + (way * 2f);
            shapes.Line(centre - (way * 6f), centre + (way * 6f), block, block, 3);
            shapes.Line(centre - (side * 6f), centre + (side * 6f), block, block, 3);
            shapes.Square(centre, block * 3f, 3);
        }

        shapes.Flush(ref surface, inks, opacity);
    }
}

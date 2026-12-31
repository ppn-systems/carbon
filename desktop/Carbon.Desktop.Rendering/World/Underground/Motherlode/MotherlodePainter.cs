// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.Mines;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Maps.Caverns.Motherlodes;
using Carbon.Maps.Data;

namespace Carbon.Desktop.Rendering.World.Underground.Motherlode;

/// <summary>
/// Draws a motherlode (ADR-194 D8) as far as it is broken: the rocks that still stand, the fresh break and the chips of
/// those that are gone, and the ore glinting in it. Allocates nothing.
/// </summary>
internal static class MotherlodePainter
{
    private const int MostCorners = 8;

    /// <summary>Gets how many stages of a lode are broken.</summary>
    public static int StagesBroken(in MapProp prop) =>
        MotherlodeStages.Broken(prop.Destructibility.CurrentDurability, prop.Destructibility.MaxDurability);

    /// <summary>Draws the lode with its middle at <paramref name="centre"/>.</summary>
    public static void Draw(
        GeometryBatch batch, in MapProp prop, Vector2 centre, float hitFlash, float time, bool still)
    {
        int broken = StagesBroken(in prop);
        MotherlodePalette palette = MotherlodePalette.Of(in prop, hitFlash);
        float pixel = WildPixels.Of(batch);
        Vector2 at = WildPixels.Snap(centre, pixel);

        batch.FillRadialGradient(at + new Vector2(0f, 12f), 58f, new ColorRgba(0, 0, 0, 125), new ColorRgba(0, 0, 0, 0), 24, 0.42f);
        batch.FillRadialGradient(at + new Vector2(0f, 6f), 66f, palette.Ore.WithAlpha(46), palette.Ore.WithAlpha(0), 24, 0.6f);

        foreach (MotherlodeLump lump in MotherlodeShape.Lumps)
        {
            if (lump.BreaksAt > broken)
            {
                DrawStanding(batch, lump, at, in palette, pixel);
            }
            else
            {
                DrawStump(batch, lump, at, in palette, pixel);
            }
        }

        DrawGlints(batch, at, broken, in palette, pixel, time, still);
    }

    private static void DrawStanding(GeometryBatch batch, MotherlodeLump lump, Vector2 at, in MotherlodePalette palette, float pixel)
    {
        Span<Vector2> corners = stackalloc Vector2[MostCorners];
        for (int i = 0; i < lump.Outline.Length; i++)
        {
            corners[i] = WildPixels.Snap(at + lump.Outline[i], pixel);
        }

        DrawFaces(batch, corners[..lump.Outline.Length], at + lump.Ridge, in palette, pixel);
        foreach (MotherlodeCrystal crystal in lump.Ores)
        {
            DrawCrystal(batch, at + crystal.At, crystal.Size, crystal.Lean, in palette, pixel);
        }
    }

    // What is left where a rock broke off: its foot, with a flat fresh break on top that shows the ore inside, and chips.
    private static void DrawStump(GeometryBatch batch, MotherlodeLump lump, Vector2 at, in MotherlodePalette palette, float pixel)
    {
        float top = float.MaxValue;
        float foot = float.MinValue;
        foreach (Vector2 corner in lump.Outline)
        {
            top = MathF.Min(top, corner.Y);
            foot = MathF.Max(foot, corner.Y);
        }

        float side = lump.Ridge.X < 0f ? -1f : 1f;
        float spread = Math.Abs(lump.Ridge.X) + 14f;
        DrawChip(batch, at + new Vector2(side * (spread + 4f), 18f + (lump.BreaksAt * 2f)), 6f, in palette, pixel);
        DrawChip(batch, at + new Vector2(side * (spread - 9f), 27f), 4f, in palette, pixel);
        DrawChip(batch, at + new Vector2(side * (spread + 13f), 9f), 3f, in palette, pixel);

        // A rock that rested on others leaves no foot of its own.
        if (foot < 0f)
        {
            return;
        }

        float cut = foot - ((foot - top) * 0.3f);
        Span<Vector2> corners = stackalloc Vector2[MostCorners];
        for (int i = 0; i < lump.Outline.Length; i++)
        {
            Vector2 corner = lump.Outline[i];
            float jag = (i & 1) == 0 ? -3f : 2f;
            corners[i] = WildPixels.Snap(at + new Vector2(corner.X * 0.96f, MathF.Max(corner.Y, cut + jag)), pixel);
        }

        Vector2 middle = at + new Vector2(lump.Ridge.X, cut + 3f);
        for (int i = 0; i < lump.Outline.Length; i++)
        {
            Vector2 a = corners[i];
            Vector2 b = corners[(i + 1) % lump.Outline.Length];
            bool top2 = a.Y < middle.Y + 2f && b.Y < middle.Y + 2f;
            batch.FillTriangle(middle, a, b, top2 ? palette.Break : palette.Side);
            batch.DrawLine(a, b, palette.Outline, pixel);
        }

        DrawCrystal(batch, middle + new Vector2(-4f, -1f), 3.5f, -0.9f, in palette, pixel);
        DrawCrystal(batch, middle + new Vector2(5f, 1f), 2.5f, 0.8f, in palette, pixel);
    }

    private static void DrawChip(GeometryBatch batch, Vector2 at, float size, in MotherlodePalette palette, float pixel)
    {
        Span<Vector2> corners =
        [
            WildPixels.Snap(at + new Vector2(-size, size * 0.3f), pixel),
            WildPixels.Snap(at + new Vector2(-size * 0.4f, -size * 0.6f), pixel),
            WildPixels.Snap(at + new Vector2(size * 0.7f, -size * 0.5f), pixel),
            WildPixels.Snap(at + new Vector2(size, size * 0.35f), pixel),
            WildPixels.Snap(at + new Vector2(0f, size * 0.65f), pixel),
        ];
        DrawFaces(batch, corners, at, in palette, pixel);
        WildPixels.Box(batch, at + new Vector2(size * 0.2f, -size * 0.1f), size * 0.55f, size * 0.4f, palette.Ore, pixel);
    }

    // Each face is lit by how far it turns to the light, which falls from above and the left.
    private static void DrawFaces(
        GeometryBatch batch, ReadOnlySpan<Vector2> corners, Vector2 ridge, in MotherlodePalette palette, float pixel)
    {
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 a = corners[i];
            Vector2 b = corners[(i + 1) % corners.Length];
            Vector2 outward = ((a + b) * 0.5f) - ridge;
            float length = outward.Length();
            float light = length > 0.01f ? Vector2.Dot(outward / length, new Vector2(-0.45f, -0.89f)) : 0f;
            ColorRgba face = light > 0.62f ? palette.Lit : light > 0.05f ? palette.Face : light > -0.6f ? palette.Side : palette.Deep;
            batch.FillTriangle(ridge, a, b, face);
        }

        for (int i = 0; i < corners.Length; i++)
        {
            batch.DrawLine(corners[i], corners[(i + 1) % corners.Length], palette.Outline, pixel);
        }
    }

    // A pointed crystal standing out of the rock: a lit half, a shaded half and a bright edge between them.
    private static void DrawCrystal(
        GeometryBatch batch, Vector2 foot, float size, float lean, in MotherlodePalette palette, float pixel)
    {
        Vector2 up = new(MathF.Sin(lean), -MathF.Cos(lean));
        Vector2 across = new(-up.Y, up.X);
        Vector2 tip = WildPixels.Snap(foot + (up * size * 1.25f), pixel);
        Vector2 left = WildPixels.Snap(foot - (across * size * 0.62f) + (up * size * 0.35f), pixel);
        Vector2 right = WildPixels.Snap(foot + (across * size * 0.62f) + (up * size * 0.35f), pixel);
        Vector2 low = WildPixels.Snap(foot - (up * size * 0.5f), pixel);

        batch.FillRadialGradient(foot + (up * size * 0.3f), size * 2.1f, palette.Ore.WithAlpha(70), palette.Ore.WithAlpha(0), 16);
        batch.FillTriangle(tip, left, low, palette.Ore);
        batch.FillTriangle(tip, low, right, palette.OreDeep);
        batch.DrawLine(tip, left, palette.Outline, pixel);
        batch.DrawLine(left, low, palette.Outline, pixel);
        batch.DrawLine(low, right, palette.Outline, pixel);
        batch.DrawLine(right, tip, palette.Outline, pixel);
        batch.DrawLine(tip, low, palette.OreBright, pixel);
        WildPixels.Box(batch, foot + (up * size * 0.7f) - (across * size * 0.2f), pixel, pixel, palette.OreBright, pixel);
    }

    // Small stars that come and go on the ore still standing.
    private static void DrawGlints(
        GeometryBatch batch, Vector2 at, int broken, in MotherlodePalette palette, float pixel, float time, bool still)
    {
        int index = 0;
        foreach (MotherlodeLump lump in MotherlodeShape.Lumps)
        {
            if (lump.BreaksAt <= broken)
            {
                continue;
            }

            MotherlodeCrystal crystal = lump.Ores[0];
            float phase = still ? (index == 0 ? 0.5f : 1f) : ((time * 0.55f) + (index * 0.37f)) % 1f;
            index++;
            float shine = 1f - (MathF.Abs(phase - 0.5f) * 6f);
            if (shine <= 0f)
            {
                continue;
            }

            Vector2 star = WildPixels.Snap(at + crystal.At + new Vector2(-1f, -crystal.Size * 0.8f), pixel);
            ColorRgba colour = palette.OreBright.WithAlpha((byte)(255f * shine));
            int reach = shine > 0.55f ? 3 : 2;
            WildPixels.Block(batch, star, -reach, 0, (reach * 2) + 1, 1, colour, pixel);
            WildPixels.Block(batch, star, 0, -reach, 1, (reach * 2) + 1, colour, pixel);
        }
    }
}

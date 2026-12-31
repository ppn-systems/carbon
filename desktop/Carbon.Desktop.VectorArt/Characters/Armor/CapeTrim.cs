// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.VectorArt.Compiled.Rigs;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.VectorArt.Characters.Armor;

/// <summary>
/// What tells one cape from another besides its dye: how its hem is cut and what is worked onto it, by the cut of the
/// chest piece. Leather is ragged and stitched, scale is scalloped, plate cloth is bordered in gold with a diamond crest,
/// a robe has a gold band and a star. Sizes are whole art pixels.
/// </summary>
internal static class CapeTrim
{
    private static readonly ColorRgba s_goldLight = new(0xFD, 0xE6, 0x8A, 255);

    /// <summary>Gets the gold of a cape's clasp and trim.</summary>
    public static ColorRgba Gold { get; } = new(0xE0, 0xB8, 0x4A, 255);

    /// <summary>Gets whether the cape hangs in two tails.</summary>
    public static bool IsSplit(ArmourStyle style) => style == ArmourStyle.Cuirass;

    /// <summary>Draws what hangs below the hem, to be drawn before the panels' cloth so that it covers the upper edge.</summary>
    /// <param name="batch">The batch.</param>
    /// <param name="space">Where the cloth lies.</param>
    /// <param name="hem">The hem.</param>
    /// <param name="style">The cut of the chest piece.</param>
    /// <param name="cloth">The cape's colour in this view.</param>
    /// <param name="ink">The outline colour.</param>
    /// <param name="pixel">One art pixel in design units; zero draws nothing.</param>
    public static void DrawBelow(GeometryBatch batch, in CapeSpace space, in CapeHem hem, ArmourStyle style, ColorRgba cloth, ColorRgba ink, float pixel)
    {
        if (pixel <= 0f)
        {
            return;
        }

        if (style is ArmourStyle.Tunic or ArmourStyle.Jerkin)
        {
            // Four tongues of uneven length with three notches between them.
            for (int i = 0; i < 4; i++)
            {
                float drop = (i & 1) == 0 ? 2.4f * pixel : 1.6f * pixel;
                Vector2 from = hem.At((i * 0.25f) + 0.02f);
                Vector2 to = hem.At((i * 0.25f) + 0.23f);
                Span<Vector2> tongue = [from - new Vector2(0f, pixel), to - new Vector2(0f, pixel), Vector2.Lerp(from, to, 0.45f) + new Vector2(0f, drop)];
                Hang(batch, in space, tongue, cloth, ink, pixel);
            }
        }
        else if (style == ArmourStyle.Scale)
        {
            int scales = Math.Max(3, (int)MathF.Round(hem.Length / (3f * pixel)));
            for (int i = 0; i < scales; i++)
            {
                Vector2 from = hem.At(i / (float)scales);
                Vector2 to = hem.At((i + 1) / (float)scales);
                Vector2 down = new(0f, 2f * pixel);
                Span<Vector2> scale =
                [
                    from - new Vector2(0f, pixel),
                    to - new Vector2(0f, pixel),
                    to + (down * 0.3f),
                    Vector2.Lerp(from, to, 0.7f) + down,
                    Vector2.Lerp(from, to, 0.3f) + down,
                    from + (down * 0.3f),
                ];
                Hang(batch, in space, scale, cloth, ink, pixel);
            }
        }
    }

    /// <summary>Works the trim onto the panels, after they are drawn.</summary>
    /// <param name="batch">The batch.</param>
    /// <param name="space">Where the cloth lies.</param>
    /// <param name="hem">The hem.</param>
    /// <param name="style">The cut of the chest piece.</param>
    /// <param name="thread">The colour of a seam.</param>
    /// <param name="showsBack">Whether the whole back of the cape is in sight, with room for a crest.</param>
    /// <param name="pixel">One art pixel in design units.</param>
    public static void DrawOn(GeometryBatch batch, in CapeSpace space, in CapeHem hem, ArmourStyle style, ColorRgba thread, bool showsBack, float pixel)
    {
        switch (style)
        {
            case ArmourStyle.Tunic or ArmourStyle.Jerkin:
                for (int i = 0; i < 4; i++)
                {
                    Band(batch, in space, hem.At((i / 4f) + 0.07f), hem.At((i / 4f) + 0.18f), 2f * pixel, pixel, thread);
                }

                break;
            case ArmourStyle.Scale:
                // The row of scales above the ones that make the hem, set between them.
                for (int i = 0; i < 3; i++)
                {
                    Vector2 rise = new(0f, 3f * pixel);
                    Vector2 from = hem.At((i / 4f) + 0.14f) - rise;
                    Vector2 to = hem.At((i / 4f) + 0.36f) - rise;
                    Span<Vector2> edge = [from, to, Vector2.Lerp(from, to, 0.5f) + new Vector2(0f, 1.6f * pixel)];
                    space.Hang(edge);
                    batch.FillConvexPolygon(edge, thread);
                }

                break;
            case ArmourStyle.Cuirass:
                Border(batch, in space, hem.Left, hem.LeftTip, hem.Middle, 1.2f * pixel, Gold);
                Border(batch, in space, hem.Right, hem.RightTip, hem.Middle, 1.2f * pixel, Gold);
                if (showsBack)
                {
                    DrawDiamond(batch, in space, pixel);
                }

                break;
            case ArmourStyle.Robe:
                Band(batch, in space, hem.Left, hem.Middle, 0f, 1.8f * pixel, Gold);
                Band(batch, in space, hem.Middle, hem.Right, 0f, 1.8f * pixel, Gold);
                Band(batch, in space, hem.Left, hem.Middle, 2.6f * pixel, 0.7f * pixel, s_goldLight);
                Band(batch, in space, hem.Middle, hem.Right, 2.6f * pixel, 0.7f * pixel, s_goldLight);
                if (showsBack)
                {
                    DrawStar(batch, in space, pixel);
                }

                break;
            case ArmourStyle.None or ArmourStyle.Cap or ArmourStyle.Hood or ArmourStyle.Greathelm or ArmourStyle.Crown
                or ArmourStyle.Circlet or ArmourStyle.Horned or ArmourStyle.Chitin or ArmourStyle.Wrap or ArmourStyle.Greaves
                or ArmourStyle.Plate or ArmourStyle.Skirt or ArmourStyle.Apron or ArmourStyle.Shoe or ArmourStyle.TallBoot
                or ArmourStyle.Sabaton or _:
                break;
        }
    }

    // The gold along the foot of one tail: it starts at the outer end and climbs the notch's side by its own width, so it
    // reaches both ends of the hem and no further.
    private static void Border(GeometryBatch batch, in CapeSpace space, Vector2 end, Vector2 tip, Vector2 notch, float width, ColorRgba colour)
    {
        Span<Vector2> strip = [end - new Vector2(0f, width), Vector2.Lerp(tip, notch, width / (tip.Y - notch.Y)), tip, end];
        space.Hang(strip);
        batch.FillConvexPolygon(strip, colour);
    }

    // A crest five art pixels each way in the middle of the back, high enough to leave cloth between it and the notch.
    private static void DrawDiamond(GeometryBatch batch, in CapeSpace space, float pixel)
    {
        Vector2 centre = new(0f, CapeSpace.JointY - 2f);
        float half = 2.6f * pixel;
        Span<Vector2> outer =
        [
            centre + new Vector2(0f, -half), centre + new Vector2(half, 0f), centre + new Vector2(0f, half), centre + new Vector2(-half, 0f),
        ];
        space.Lay(outer);
        batch.FillConvexPolygon(outer, Gold);
        Span<Vector2> facet =
        [
            centre + new Vector2(0f, -half * 0.6f), centre + new Vector2(0f, 0f), centre + new Vector2(-half * 0.6f, 0f),
        ];
        space.Lay(facet);
        batch.FillConvexPolygon(facet, s_goldLight);
    }

    // Four long points: two slender diamonds across one another.
    private static void DrawStar(GeometryBatch batch, in CapeSpace space, float pixel)
    {
        Vector2 centre = new(0f, CapeSpace.JointY - pixel);
        float reach = 3f * pixel;
        float thin = 0.9f * pixel;
        Span<Vector2> upright =
        [
            centre + new Vector2(0f, -reach), centre + new Vector2(thin, 0f), centre + new Vector2(0f, reach), centre + new Vector2(-thin, 0f),
        ];
        Span<Vector2> across =
        [
            centre + new Vector2(-reach, 0f), centre + new Vector2(0f, -thin), centre + new Vector2(reach, 0f), centre + new Vector2(0f, thin),
        ];
        space.Lay(upright);
        space.Lay(across);
        batch.FillConvexPolygon(upright, Gold);
        batch.FillConvexPolygon(across, Gold);
        Span<Vector2> heart =
        [
            centre + new Vector2(0f, -thin), centre + new Vector2(thin, 0f), centre + new Vector2(0f, thin), centre + new Vector2(-thin, 0f),
        ];
        space.Lay(heart);
        batch.FillConvexPolygon(heart, s_goldLight);
    }

    // A strip along the hem, its lower edge the given height above it.
    private static void Band(GeometryBatch batch, in CapeSpace space, Vector2 from, Vector2 to, float above, float width, ColorRgba colour)
    {
        Span<Vector2> strip =
        [
            from - new Vector2(0f, above + width), to - new Vector2(0f, above + width), to - new Vector2(0f, above), from - new Vector2(0f, above),
        ];
        space.Hang(strip);
        batch.FillConvexPolygon(strip, colour);
    }

    private static void Hang(GeometryBatch batch, in CapeSpace space, Span<Vector2> piece, ColorRgba cloth, ColorRgba ink, float pixel)
    {
        space.Hang(piece);
        // The first edge lies under the panel's cloth.
        CapeSpace.Outline(batch, piece, ink, pixel, 1);
        batch.FillConvexPolygon(piece, cloth);
    }
}

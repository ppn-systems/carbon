// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// The instrument itself in cells: a wooden frame with brass fittings and a reel on top, the column of water with the net
/// band and the fish in it, and the tube of the gauge. Light falls from the upper left (docs/art/look.md rule 2).
/// </summary>
internal static class FightInstrument
{
    /// <summary>Cells across the frame.</summary>
    public const int Width = 24;

    /// <summary>Cells of frame above and below the water.</summary>
    public const int Edge = 3;

    /// <summary>Cells the reel stands over the frame.</summary>
    public const int Crown = FightArt.ReelHeight - 2;

    /// <summary>The first cell of the water.</summary>
    public const int WaterLeft = 3;

    /// <summary>Cells across the water.</summary>
    public const int WaterWidth = 14;

    private const int TubeLeft = 19;
    private const int TubeWidth = 3;
    private const int TubeHead = FightArt.SignHeight + 2;
    private const int SandHeight = 4;

    private static readonly ColorRgba s_outline = new(30, 20, 18, 255);
    private static readonly ColorRgba s_woodLight = new(184, 130, 74, 255);
    private static readonly ColorRgba s_wood = new(138, 92, 54, 255);
    private static readonly ColorRgba s_woodDark = new(92, 58, 46, 255);
    private static readonly ColorRgba s_brassLight = new(246, 222, 150, 255);
    private static readonly ColorRgba s_brass = new(190, 156, 98, 255);
    private static readonly ColorRgba s_brassDark = new(124, 92, 66, 255);

    // The water darkens with depth in four hard bands.
    private static readonly ColorRgba s_shallow = new(86, 164, 186, 255);
    private static readonly ColorRgba s_upper = new(52, 122, 164, 255);
    private static readonly ColorRgba s_lower = new(36, 86, 136, 255);
    private static readonly ColorRgba s_deep = new(28, 58, 102, 255);
    private static readonly ColorRgba s_glint = new(206, 240, 236, 255);
    private static readonly ColorRgba s_bubble = new(196, 232, 240, 170);
    private static readonly ColorRgba s_sandLight = new(214, 190, 134, 255);
    private static readonly ColorRgba s_sand = new(166, 140, 100, 255);
    private static readonly ColorRgba s_weed = new(64, 132, 88, 255);
    private static readonly ColorRgba s_weedDark = new(42, 94, 76, 255);

    private static readonly ColorRgba s_net = new(170, 244, 186, 92);
    private static readonly ColorRgba s_netLight = new(236, 255, 220, 110);
    private static readonly ColorRgba s_netRim = new(232, 255, 208, 255);
    private static readonly ColorRgba s_netGlow = new(196, 255, 176, 92);
    private static readonly ColorRgba s_netOff = new(206, 150, 110, 40);
    private static readonly ColorRgba s_netOffRim = new(178, 124, 92, 255);
    private static readonly ColorRgba s_cork = new(232, 204, 150, 255);

    private static readonly ColorRgba s_tube = new(12, 18, 30, 255);
    private static readonly ColorRgba s_tubeGlass = new(255, 255, 255, 38);
    private static readonly ColorRgba s_low = new(208, 70, 62, 255);
    private static readonly ColorRgba s_middle = new(232, 172, 62, 255);
    private static readonly ColorRgba s_high = new(112, 206, 116, 255);

    /// <summary>Draws the frame, its fittings and the reel. <paramref name="water"/> is the cells of water down.</summary>
    public static void Frame(in FightPen pen, int water)
    {
        int height = water + (Edge * 2);

        // A soft shadow to the lower right, then the board.
        pen.Fill(2, height, Width, 2, new ColorRgba(18, 22, 40, 90));
        pen.Fill(Width, 2, 2, height - 2, new ColorRgba(18, 22, 40, 90));
        pen.Fill(1, 1, Width - 2, height - 2, s_wood);
        pen.Rim(0, 0, Width, height, s_outline, round: true);

        // Lit upper and left faces, shaded lower and right ones.
        pen.Fill(1, 1, Width - 2, 1, s_woodLight);
        pen.Fill(1, 2, 1, height - 3, s_woodLight);
        pen.Fill(2, height - 2, Width - 3, 1, s_woodDark);
        pen.Fill(Width - 2, 2, 1, height - 3, s_woodDark);
        pen.Fill(WaterLeft + WaterWidth + 1, Edge, 1, water, s_woodLight);

        // The grain: a few short strokes, in clusters.
        for (int at = 9; at < height - 14; at += 19)
        {
            pen.Fill(1, at, 1, 4, s_wood);
            pen.Fill(Width - 2, at + 7, 1, 6, s_wood);
        }

        pen.Rim(WaterLeft - 1, Edge - 1, WaterWidth + 2, water + 2, s_outline, round: false);
        Corner(in pen, 0, 0, 1, 1);
        Corner(in pen, Width - 1, 0, -1, 1);
        Corner(in pen, 0, height - 1, 1, -1);
        Corner(in pen, Width - 1, height - 1, -1, -1);
        FightArt.Reel(in pen, ((Width - FightArt.ReelWidth) / 2) + 1, -Crown);
    }

    /// <summary>Draws the water with its surface, bubbles and bed. A time of 0 stands still.</summary>
    public static void Water(in FightPen pen, int water, float time)
    {
        int quarter = water / 4;
        pen.Fill(WaterLeft, Edge, WaterWidth, quarter, s_shallow);
        pen.Fill(WaterLeft, Edge + quarter, WaterWidth, quarter, s_upper);
        pen.Fill(WaterLeft, Edge + (quarter * 2), WaterWidth, quarter, s_lower);
        pen.Fill(WaterLeft, Edge + (quarter * 3), WaterWidth, water - (quarter * 3), s_deep);

        // Two shafts of light lean down through the upper water.
        for (int row = 1; row < quarter * 2; row++)
        {
            int slant = row / 4;
            float fade = 1f - (row / (quarter * 2f));
            pen.Fill(WaterLeft + Math.Min(2 + slant, WaterWidth - 3), Edge + row, 3, 1, s_glint.WithAlphaFactor(0.16f * fade));
            pen.Fill(WaterLeft + Math.Min(9 + slant, WaterWidth - 1), Edge + row, 1, 1, s_glint.WithAlphaFactor(0.2f * fade));
        }

        // The surface catches the light; two glints drift along it.
        pen.Fill(WaterLeft, Edge, WaterWidth, 1, s_glint.WithAlphaFactor(0.55f));
        int drift = (int)(time * 3f);
        pen.Fill(WaterLeft + ((3 + drift) % (WaterWidth - 5)), Edge + 1, 4, 1, s_glint);
        pen.Fill(WaterLeft + ((12 + drift) % (WaterWidth - 3)), Edge + 3, 2, 1, s_glint.WithAlphaFactor(0.6f));

        Bubble(in pen, water, time, 1, 0, big: true);
        Bubble(in pen, water, time, 11, 31, big: false);
        Bubble(in pen, water, time, 6, 57, big: false);

        int bed = Edge + water - SandHeight;
        pen.Fill(WaterLeft, bed + 1, WaterWidth, SandHeight - 1, s_sand);
        pen.Fill(WaterLeft, bed + 1, 5, 1, s_sandLight);
        pen.Fill(WaterLeft + 2, bed, 3, 1, s_sandLight);
        pen.Fill(WaterLeft + 8, bed + 1, 3, 1, s_sandLight);
        pen.Fill(WaterLeft + 6, bed + 3, 2, 1, s_sandLight);
        pen.Fill(WaterLeft + 11, bed + 2, 2, 1, s_sandLight);
        int sway = (int)(time * 0.8f) & 1;
        Weed(in pen, WaterLeft + 11, bed + 1, 9, sway);
        Weed(in pen, WaterLeft + 9, bed + 1, 5, 1 - sway);
        Weed(in pen, WaterLeft + 1, bed + 1, 5, 1 - sway);
    }

    /// <summary>
    /// Draws the net band the player raises: clear enough to see water through, bright and glowing while it covers the fish,
    /// dull and warm while it does not.
    /// </summary>
    public static void Net(in FightPen pen, int top, int height, bool covering)
    {
        if (covering)
        {
            pen.Rim(WaterLeft - 1, top - 1, WaterWidth + 2, height + 2, s_netGlow, round: true);
        }

        pen.Fill(WaterLeft + 1, top + 1, WaterWidth - 2, height - 2, covering ? s_net : s_netOff);
        if (covering)
        {
            pen.Fill(WaterLeft + 2, top + 1, WaterWidth - 4, 1, s_netLight);
            pen.Fill(WaterLeft + 1, top + 2, 1, height - 4, s_netLight);
        }

        // The mesh: knots on a slant, so that it reads as a net and not as a slab.
        for (int row = 3; row < height - 2; row += 4)
        {
            for (int column = 3 + (((row / 4) & 1) * 2); column < WaterWidth - 2; column += 4)
            {
                pen.Fill(WaterLeft + column, top + row, 1, 1, covering ? s_netLight : s_netOff);
            }
        }

        pen.Rim(WaterLeft, top, WaterWidth, height, covering ? s_netRim : s_netOffRim, round: true);
        pen.Fill(WaterLeft, top + 1, 1, 2, s_cork);
        pen.Fill(WaterLeft + WaterWidth - 1, top + 1, 1, 2, s_cork);
    }

    /// <summary>
    /// Draws the two brass points on the walls of the water at the fish's own point, the one the net has to hold: the
    /// figure is taller than a small net, so the eye is told which part of it counts.
    /// </summary>
    public static void Point(in FightPen pen, int row)
    {
        for (int side = 0; side < 2; side++)
        {
            int wall = side == 0 ? WaterLeft - 2 : WaterLeft + WaterWidth + 1;
            int inward = side == 0 ? 1 : -1;

            // An arrowhead on the frame, its tip just inside the water, clear of the fins.
            pen.Fill(wall, row - 3, 1, 7, s_outline);
            pen.Fill(wall, row - 2, 1, 5, s_brassLight);
            pen.Fill(wall + inward, row - 2, 1, 5, s_outline);
            pen.Fill(wall + inward, row - 1, 1, 3, s_brassLight);
            pen.Fill(wall + (inward * 2), row - 1, 1, 3, s_outline);
            pen.Fill(wall + (inward * 2), row, 1, 1, s_brassLight);
        }
    }

    /// <summary>
    /// Draws the gauge: <paramref name="share"/> of the tube filled, red through amber to green, under the sign of the goal.
    /// <paramref name="shimmer"/> is the cell of a moving glint from the bottom, or -1; <paramref name="pulse"/> 0 to 1
    /// reddens the empty tube.
    /// </summary>
    public static void Gauge(in FightPen pen, int water, float share, int shimmer, float pulse)
    {
        int top = Edge + TubeHead;
        int height = water - TubeHead;
        pen.Fill(TubeLeft - 1, Edge - 1, TubeWidth + 2, FightArt.SignHeight + 2, s_outline);
        pen.Fill(TubeLeft - 1, Edge, TubeWidth + 2, FightArt.SignHeight, s_tube);
        FightArt.Sign(in pen, TubeLeft - 1, Edge, share >= 0.85f);
        pen.Rim(TubeLeft - 1, top - 1, TubeWidth + 2, height + 2, s_outline, round: true);
        pen.Fill(TubeLeft, top, TubeWidth, height, s_tube);
        if (pulse > 0f)
        {
            pen.Fill(TubeLeft, top, TubeWidth, height, s_low.WithAlphaFactor(pulse * 0.45f));
        }

        int filled = (int)MathF.Round(height * Math.Clamp(share, 0f, 1f));
        ColorRgba colour = share < 0.5f
            ? LerpKeepingAlpha(s_low, s_middle, Math.Clamp((share - 0.15f) / 0.3f, 0f, 1f))
            : LerpKeepingAlpha(s_middle, s_high, Math.Clamp((share - 0.55f) / 0.25f, 0f, 1f));
        int surface = top + height - filled;
        pen.Fill(TubeLeft, surface, TubeWidth, filled, colour);
        if (filled > 0)
        {
            pen.Fill(TubeLeft, surface, 1, filled, LerpKeepingAlpha(colour, ColorRgba.White, 0.4f));
            pen.Fill(TubeLeft + TubeWidth - 1, surface, 1, filled, LerpKeepingAlpha(colour, s_outline, 0.35f));
            pen.Fill(TubeLeft, surface, TubeWidth, 1, LerpKeepingAlpha(colour, ColorRgba.White, 0.7f));
        }

        if (shimmer >= 0 && shimmer < filled - 1)
        {
            pen.Fill(TubeLeft, top + height - shimmer - 2, TubeWidth, 2, s_netLight);
        }

        pen.Fill(TubeLeft + 1, top, 1, height, s_tubeGlass);
        for (int quarter = 1; quarter < 4; quarter++)
        {
            int at = top + height - (height * quarter / 4);
            pen.Fill(TubeLeft + TubeWidth + 1, at, 1, 1, s_brassLight);
            pen.Fill(TubeLeft + TubeWidth + 1, at + 1, 1, 1, s_outline);
        }
    }

    // A brass corner: two short arms and a rivet, running inwards from (x, y).
    private static void Corner(in FightPen pen, int x, int y, int across, int down)
    {
        for (int step = 1; step < 5; step++)
        {
            pen.Fill(x + (across * step), y + down, 1, 1, down > 0 ? s_brassLight : s_brass);
            pen.Fill(x + across, y + (down * step), 1, 1, across > 0 ? s_brassLight : s_brass);
        }

        pen.Fill(x + (across * 2), y + (down * 2), 1, 1, s_brassDark);
        pen.Fill(x + across, y + down, 1, 1, s_brassLight);
    }

    private static void Bubble(in FightPen pen, int water, float time, int column, int phase, bool big)
    {
        int span = water - SandHeight - 6;
        int row = Edge + water - SandHeight - 2 - (((int)(time * 7f) + phase) % span);
        if (big)
        {
            // A ring with a lit top left.
            pen.Rim(WaterLeft + column, row, 3, 3, s_bubble, round: true);
            pen.Fill(WaterLeft + column, row, 1, 1, s_bubble.WithAlphaFactor(0.5f));
        }
        else
        {
            pen.Fill(WaterLeft + column, row, 1, 1, s_bubble);
        }
    }

    private static void Weed(in FightPen pen, int x, int foot, int height, int sway)
    {
        for (int up = 0; up < height; up++)
        {
            int lean = up > height / 2 ? sway : 0;
            pen.Fill(x + lean, foot - up, 1, 1, (up & 2) == 0 ? s_weed : s_weedDark);
            if (up % 3 == 1)
            {
                pen.Fill(x + lean + ((up & 1) == 0 ? -1 : 1), foot - up, 1, 1, s_weed);
            }
        }
    }

    private static ColorRgba LerpKeepingAlpha(ColorRgba from, ColorRgba to, float share) => new(
        (byte)float.Lerp(from.R, to.R, share),
        (byte)float.Lerp(from.G, to.G, share),
        (byte)float.Lerp(from.B, to.B, share),
        from.A);
}

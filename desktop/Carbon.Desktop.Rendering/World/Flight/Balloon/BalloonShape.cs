// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>
/// The form of the balloon, about 46 cells wide and 87 high: an envelope of eight gores with a brass band, a scalloped
/// skirt and a net, ropes, a woven basket with sandbags and lanterns. Built once; painting replays its runs.
/// </summary>
internal static class BalloonShape
{
    /// <summary>The envelope's top row, above the basket's foot.</summary>
    public const int CrownRow = -85;

    /// <summary>The rows the mast and its pennant take above the crown.</summary>
    public const int PennantRows = 10;

    /// <summary>The first row of the lower third of the envelope, which the burner lights from inside.</summary>
    public const int LitRow = -59;

    /// <summary>The first row of the envelope's foot, which the flame lights most.</summary>
    public const int GlowRow = -51;

    /// <summary>The rows the skirt ring takes.</summary>
    public const int SkirtRow = -45;

    /// <summary>The row of the burner's mouth, where its flame stands.</summary>
    public const int BurnerRow = -39;

    /// <summary>The top row of the basket's rim: what stands in the basket shows above it.</summary>
    public const int RimRow = -13;

    private const int EnvelopeRows = SkirtRow - CrownRow;
    private const float HalfWidest = 22.5f;
    private const float HalfMouth = 7.5f;
    private const float Widest = 0.43f;

    private static readonly Vector3 s_light = Vector3.Normalize(new Vector3(-0.55f, -0.62f, 0.56f));

    /// <summary>Gets what lies behind a passenger: envelope, skirt, ropes, burner and the far edge of the rim.</summary>
    public static BalloonRun[] Back { get; } = BuildBack();

    /// <summary>Gets what lies in front of a passenger: the rim and the basket.</summary>
    public static BalloonRun[] Front { get; } = BuildFront();

    /// <summary>Gets what hangs on the basket and swings behind it: the sandbags and the lanterns.</summary>
    public static BalloonRun[] Hung { get; } = BuildHung();

    /// <summary>Returns the half width of the envelope <paramref name="row"/> rows above the basket's foot.</summary>
    public static float HalfWidthAt(int row)
    {
        float t = (row - CrownRow + 0.5f) / EnvelopeRows;
        if (t <= Widest)
        {
            float up = (Widest - t) / Widest;
            return HalfWidest * MathF.Pow(MathF.Max(0f, 1f - MathF.Pow(up, 2.2f)), 1f / 2f);
        }

        float down = (t - Widest) / (1f - Widest);
        return HalfMouth + ((HalfWidest - HalfMouth) * MathF.Cos(MathF.PI * 0.5f * MathF.Pow(down, 1.35f)));
    }

    private static BalloonRun[] BuildBack()
    {
        BalloonGrid grid = new();

        // The far edge of the rim, seen over what stands in the basket.
        grid.Rectangle(-9, RimRow - 2, 18, 2, BalloonMaterial.Weave, 0);

        // Ropes from the skirt to the corners of the rim, and two struts that carry the burner.
        grid.Line(-7, SkirtRow + 2, -10, RimRow - 1, BalloonMaterial.Rope, 2);
        grid.Line(7, SkirtRow + 2, 10, RimRow - 1, BalloonMaterial.Rope, 0);
        grid.Line(-4, SkirtRow + 2, -8, RimRow - 2, BalloonMaterial.Rope, 1);
        grid.Line(4, SkirtRow + 2, 8, RimRow - 2, BalloonMaterial.Rope, 0);
        grid.Line(-6, SkirtRow + 2, -3, BurnerRow + 1, BalloonMaterial.Rope, 0);
        grid.Line(6, SkirtRow + 2, 3, BurnerRow + 1, BalloonMaterial.Rope, 0);
        grid.Rectangle(-3, BurnerRow, 7, 1, BalloonMaterial.Brass, 2);
        grid.Rectangle(-3, BurnerRow + 1, 7, 1, BalloonMaterial.Brass, 0);
        grid.Rectangle(-1, BurnerRow + 2, 3, 1, BalloonMaterial.Outline);

        Envelope(grid);
        Skirt(grid);

        // The crown cap and the pennant's mast.
        grid.Rectangle(-3, CrownRow - 1, 7, 1, BalloonMaterial.Brass, 2);
        grid.Rectangle(-4, CrownRow, 4, 1, BalloonMaterial.Brass, 2);
        grid.Rectangle(0, CrownRow, 4, 1, BalloonMaterial.Brass, 1);
        grid.Rectangle(0, CrownRow - 8, 1, 7, BalloonMaterial.Outline);
        return grid.ToRuns();
    }

    private static void Envelope(BalloonGrid grid)
    {
        for (int row = CrownRow; row < SkirtRow; row++)
        {
            float half = HalfWidthAt(row);
            float slope = (HalfWidthAt(Math.Min(row + 1, SkirtRow - 1)) - HalfWidthAt(Math.Max(row - 1, CrownRow))) * 0.5f;
            int left = (int)MathF.Round(-half);
            int right = (int)MathF.Round(half);
            for (int x = left; x <= right; x++)
            {
                float across = Math.Clamp(x / (half + 0.5f), -0.999f, 0.999f);
                float angle = MathF.Asin(across);
                float light = Vector3.Dot(Vector3.Normalize(new Vector3(across, -slope * 0.9f, MathF.Cos(angle))), s_light);
                int value = light > 0.74f ? 2 : light > 0.24f ? 1 : 0;
                grid.Set(x, row, Gore(angle), value);
            }

            // The net follows the gores, a knot of one cell every other row.
            if ((row & 1) == 0)
            {
                for (int seam = -2; seam <= 1; seam++)
                {
                    int x = (int)MathF.Round((half + 0.5f) * MathF.Sin((seam + 0.5f) * (MathF.PI / 4f)));
                    grid.Set(x, row, BalloonMaterial.Net, seam < 0 ? 1 : 0);
                }
            }

            // The brass band, a third above the skirt, with a shade cell under it.
            int band = SkirtRow - (EnvelopeRows / 3);
            if (row >= band && row < band + 3)
            {
                for (int x = left; x <= right; x++)
                {
                    float across = x / (half + 0.5f);
                    int value = row == band + 2 || across > 0.55f ? 0 : across < -0.25f ? 2 : 1;
                    grid.Set(x, row, BalloonMaterial.Brass, value);
                }

                if (row == band + 1)
                {
                    for (int x = left + 3; x < right - 1; x += 5)
                    {
                        grid.Set(x, row, BalloonMaterial.Crimson, x < 0 ? 2 : 1);
                        grid.Set(x + 1, row, BalloonMaterial.Crimson, x < 0 ? 1 : 0);
                    }
                }
            }
        }

        Outline(grid);
    }

    private static void Outline(BalloonGrid grid)
    {
        for (int row = CrownRow; row < SkirtRow; row++)
        {
            int half = (int)MathF.Round(HalfWidthAt(row));
            grid.Set(-half - 1, row, BalloonMaterial.Outline);
            grid.Set(half + 1, row, BalloonMaterial.Outline);

            // Where the profile steps by more than one cell, the step is closed.
            int above = row == CrownRow ? -1 : (int)MathF.Round(HalfWidthAt(row - 1));
            for (int x = Math.Max(0, above + 1); x <= half; x++)
            {
                grid.Set(-x, row - 1, BalloonMaterial.Outline);
                grid.Set(x, row - 1, BalloonMaterial.Outline);
            }

            int below = row == SkirtRow - 1 ? half : (int)MathF.Round(HalfWidthAt(row + 1));
            for (int x = below + 1; x <= half; x++)
            {
                grid.Set(-x, row + 1, BalloonMaterial.Outline);
                grid.Set(x, row + 1, BalloonMaterial.Outline);
            }
        }
    }

    // Eight gores all round, of which the middle one, one on each side of it and half of the outermost ones show.
    private static BalloonMaterial Gore(float angle)
    {
        int gore = (int)MathF.Floor((angle / (MathF.PI / 4f)) + 0.5f);
        return (gore & 1) == 0 ? BalloonMaterial.Cream : BalloonMaterial.Crimson;
    }

    private static void Skirt(BalloonGrid grid)
    {
        int half = (int)HalfMouth + 1;
        grid.Rectangle(-half, SkirtRow, (2 * half) + 1, 1, BalloonMaterial.Brass, 2);
        grid.Set(-half - 1, SkirtRow, BalloonMaterial.Outline);
        grid.Set(half + 1, SkirtRow, BalloonMaterial.Outline);
        for (int x = -half; x <= half; x++)
        {
            // Scallops of three cells with a notch between them.
            int place = (x + half) % 4;
            BalloonMaterial cloth = (((x + half) / 4) & 1) == 0 ? BalloonMaterial.Crimson : BalloonMaterial.Cream;
            int value = x < -3 ? 2 : x > 3 ? 0 : 1;
            if (place == 3)
            {
                grid.Set(x, SkirtRow + 1, BalloonMaterial.Outline);
                continue;
            }

            grid.Set(x, SkirtRow + 1, cloth, value);
            grid.Set(x, SkirtRow + 2, place == 1 ? cloth : BalloonMaterial.Outline, value);
            if (place == 1)
            {
                grid.Set(x, SkirtRow + 3, BalloonMaterial.Outline);
            }
        }

        grid.Set(-half - 1, SkirtRow + 1, BalloonMaterial.Outline);
        grid.Set(half + 1, SkirtRow + 1, BalloonMaterial.Outline);
    }

    private static BalloonRun[] BuildFront()
    {
        BalloonGrid grid = new();

        // The rim: a rolled edge, lit from the left.
        grid.Rectangle(-11, RimRow, 23, 1, BalloonMaterial.Wicker, 2);
        grid.Rectangle(-11, RimRow + 1, 23, 1, BalloonMaterial.Wicker, 1);
        grid.Rectangle(6, RimRow, 6, 1, BalloonMaterial.Wicker, 1);
        grid.Rectangle(7, RimRow + 1, 5, 1, BalloonMaterial.Wicker, 0);
        grid.Rectangle(-10, RimRow + 2, 21, 1, BalloonMaterial.Weave, 0);

        // The body, woven in two browns, narrower at its foot.
        for (int y = RimRow + 3; y < 0; y++)
        {
            int half = y >= -2 ? 8 : 9;
            for (int x = -half; x <= half; x++)
            {
                bool strand = ((((x + 40) / 2) + ((y + 40) / 2)) & 1) == 0;
                int value = x < -half + 3 ? 2 : x > half - 4 || y == -1 ? 0 : 1;
                grid.Set(x, y, strand ? BalloonMaterial.Wicker : BalloonMaterial.Weave, value);
            }
        }

        grid.Outline();
        return grid.ToRuns();
    }

    private static BalloonRun[] BuildHung()
    {
        BalloonGrid grid = new();
        Sandbag(grid, -13, RimRow + 4);
        Sandbag(grid, 10, RimRow + 5);
        Lantern(grid, -15, RimRow - 4);
        Lantern(grid, 13, RimRow - 4);
        return grid.ToRuns();
    }

    private static void Sandbag(BalloonGrid grid, int x, int y)
    {
        grid.Line(x + 1, y - 3, x + 1, y - 1, BalloonMaterial.Outline);
        grid.Rectangle(x - 1, y, 6, 6, BalloonMaterial.Outline);
        grid.Rectangle(x, y - 1, 4, 8, BalloonMaterial.Outline);
        grid.Rectangle(x + 1, y, 2, 1, BalloonMaterial.Sand, 2);
        grid.Rectangle(x, y + 1, 4, 5, BalloonMaterial.Sand, 1);
        grid.Rectangle(x, y + 1, 1, 4, BalloonMaterial.Sand, 2);
        grid.Rectangle(x + 3, y + 2, 1, 4, BalloonMaterial.Sand, 0);
        grid.Rectangle(x + 1, y + 5, 3, 1, BalloonMaterial.Sand, 0);
    }

    private static void Lantern(BalloonGrid grid, int x, int y)
    {
        grid.Rectangle(x - 1, y, 5, 6, BalloonMaterial.Outline);
        grid.Rectangle(x, y - 1, 3, 1, BalloonMaterial.Brass, 1);
        grid.Set(x + 1, y - 2, BalloonMaterial.Outline);
        grid.Rectangle(x, y + 1, 3, 3, BalloonMaterial.Glass, 1);
        grid.Rectangle(x, y + 1, 1, 3, BalloonMaterial.Glass, 0);
        grid.Set(x + 1, y + 2, BalloonMaterial.Glass, 2);
        grid.Rectangle(x, y + 4, 3, 1, BalloonMaterial.Brass, 0);
    }
}

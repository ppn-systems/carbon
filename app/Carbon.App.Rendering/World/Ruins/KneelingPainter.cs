// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Rendering.Cells;

namespace Carbon.App.Rendering.World.Ruins;

/// <summary>
/// A worn figure on its knees, head bowed, hands held out as to a fire, its face worn away. The first look faces east, the
/// second west, each lit from the upper left.
/// </summary>
internal static class KneelingPainter
{
    public const int Width = 36;
    public const int Height = 46;
    public const int AnchorX = 18;
    public const int Foot = 43;

    public static void Paint(CellSketch<RuinInk> s, int look)
    {
        ArgumentNullException.ThrowIfNull(s);
        bool west = look != 0;
        int At(int x) => west ? Width - x : x;

        void Part(ReadOnlySpan<(int X, int Y)> points)
        {
            Span<System.Numerics.Vector2> placed = stackalloc System.Numerics.Vector2[points.Length];
            for (int i = 0; i < points.Length; i++)
            {
                placed[i] = new(At(points[i].X), points[i].Y);
            }

            RuinMasonry.Stone(s, placed);
        }

        Part([(3, 44), (3, 39), (5, 37), (31, 37), (33, 39), (33, 44)]);
        s.Seal();

        // The sole of the foot behind, the shin along the ground, the thigh down to the knee ahead.
        Part([(4, 38), (4, 32), (7, 30), (9, 33), (24, 34), (25, 38)]);
        s.Seal();
        Part([(6, 30), (9, 26), (15, 26), (24, 30), (26, 33), (25, 37), (20, 37), (12, 34), (7, 34)]);
        s.Seal();

        // The back, curved forward from the hips to a heavy shoulder.
        Part([(7, 29), (7, 21), (9, 15), (13, 11), (18, 10), (22, 13), (22, 18), (18, 22), (16, 29)]);
        s.Seal();

        // The head bowed low and forward, with nothing of a face.
        Part([(18, 12), (20, 8), (24, 7), (28, 9), (29, 13), (28, 18), (24, 19), (21, 16)]);
        s.Seal();

        // The arm down to the elbow and out again, the two hands cupped and turned up.
        Part([(13, 16), (18, 15), (20, 23), (27, 24), (27, 28), (17, 29), (14, 24)]);
        s.Seal();
        Part([(26, 24), (29, 25), (31, 20), (33, 19), (33, 25), (31, 28), (26, 28)]);
        s.Seal();

        RuinMasonry.Growth(s, west ? 21 : 9, 16, 4, 7);
        s.Settle();
        RuinMasonry.Fallen(s, west ? 2 : 28, 45, 5, 3);
    }
}

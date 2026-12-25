// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The few ways the hammer is held.</summary>
internal enum HammerPose : byte
{
    /// <summary>Head on the floor, leaning beside the stump.</summary>
    Rest = 0,

    Raised = 1,
    Falling = 2,
    Struck = 3,
    Lifted = 4,
}

/// <summary>
/// The hammer drawn in its poses, each cut once. The smith's hand holds the end of the handle: every pose but the rest
/// one turns about it.
/// </summary>
internal static class HammerArt
{
    /// <summary>Cells from the hand to the middle of the head.</summary>
    public const int Reach = 20;

    /// <summary>Cells from the middle of the head to its striking face.</summary>
    public const int HalfHead = 7;

    private static readonly Material s_steel = new(new ColorRgba(222, 228, 240, 255), new ColorRgba(132, 140, 166, 255), new ColorRgba(76, 78, 112, 255));
    private static readonly Material s_face = new(new ColorRgba(240, 244, 252, 255), new ColorRgba(176, 184, 206, 255), new ColorRgba(96, 100, 134, 255));
    private static readonly Material s_grip = new(new ColorRgba(190, 138, 86, 255), new ColorRgba(132, 86, 54, 255), new ColorRgba(84, 52, 46, 255));
    private static readonly Material s_wrap = new(new ColorRgba(120, 76, 60, 255), new ColorRgba(92, 56, 50, 255), new ColorRgba(64, 38, 44, 255));

    // Degrees on the screen (zero east, a quarter turn south) from the hand to the head.
    private static readonly PixelSprite[] s_poses = [Cut(101f), Cut(244f), Cut(221f), Cut(180f), Cut(197f)];

    /// <summary>Paints <paramref name="pose"/> with the hand at a cell.</summary>
    public static void Paint(in StageCanvas canvas, HammerPose pose, int handColumn, int handRow) =>
        s_poses[(int)pose].Paint(in canvas, handColumn, handRow);

    private static PixelSprite Cut(float degrees)
    {
        (float sin, float cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        Vector2 along = new(cos, sin);
        Vector2 across = new(-sin, cos);
        Vector2 head = along * Reach;

        Vector2[] Box(Vector2 centre, float halfAlong, float halfAcross) =>
        [
            centre + (along * halfAlong) + (across * halfAcross),
            centre - (along * halfAlong) + (across * halfAcross),
            centre - (along * halfAlong) - (across * halfAcross),
            centre + (along * halfAlong) - (across * halfAcross),
        ];

        return PixelSculpt.Cut(
            -32,
            -32,
            64,
            64,
            [
                new(s_grip, Box(along * (Reach * 0.45f), Reach * 0.5f, 1.6f)),
                new(s_wrap, Box(along * 3f, 3f, 1.9f)),
                new(s_steel, Box(head, 4.5f, HalfHead)),
                new(s_face, Box(head - (across * (HalfHead - 1.2f)), 5.2f, 1.4f)),
                new(s_face, Box(head + (across * (HalfHead - 1.2f)), 5.2f, 1.4f)),
            ]);
    }
}

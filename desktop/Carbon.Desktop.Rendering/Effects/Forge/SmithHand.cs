// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>
/// Where the smith's hand holds the hammer: off the item's right so that the struck head rests on it, and lower beside
/// the stump when the hammer is set down.
/// </summary>
internal static class SmithHand
{
    /// <summary>
    /// The hand's row for <paramref name="pose"/> over an item whose top is at <paramref name="contactRow"/>. Over a tall
    /// item the swing is shorter, so the head never leaves the top of the stage.
    /// </summary>
    public static int RowFor(HammerPose pose, int contactRow) => pose == HammerPose.Rest
        ? SmithAnchors.Floor - 4 - (HammerArt.HaftLength - 2)
        : Math.Max(contactRow - HammerArt.HalfHead, 1 - HammerArt.TopOf(pose));

    public static void Paint(in StageCanvas canvas, HammerPose pose, int contactRow) =>
        HammerArt.Paint(
            in canvas,
            pose,
            SmithAnchors.ImpactColumn + HammerArt.HaftLength + (pose == HammerPose.Rest ? 4 : 0),
            RowFor(pose, contactRow));
}

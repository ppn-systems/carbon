// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>
/// Where the smith's hand holds the hammer: off the item's right so that the struck head rests on it, and lower beside
/// the stump when the hammer is set down.
/// </summary>
internal static class SmithHand
{
    public static void Paint(in StageCanvas canvas, HammerPose pose, int contactRow)
    {
        bool rest = pose == HammerPose.Rest;
        HammerArt.Paint(
            in canvas,
            pose,
            rest ? SmithAnchors.ImpactColumn + HammerArt.HaftLength + 4 : SmithAnchors.ImpactColumn + HammerArt.HaftLength,
            rest ? SmithAnchors.Floor - 4 - (HammerArt.HaftLength - 2) : contactRow - HammerArt.HalfHead);
    }
}

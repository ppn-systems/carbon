// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Effects.Forge;

/// <summary>The hammer at one moment, and what a blow does to the item and the stage, in cells.</summary>
internal readonly record struct HammerBeat(HammerPose Pose, int Dip, int Shake)
{
    public static HammerBeat Rest => new(HammerPose.Rest, 0, 0);

    /// <summary>Gets the hammer lifted clear, with nothing pushed.</summary>
    public static HammerBeat Held(HammerPose pose) => new(pose, 0, 0);
}

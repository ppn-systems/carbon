// Copyright (c) 2026 PPN Systems. All rights reserved.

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

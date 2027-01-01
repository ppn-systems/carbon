// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Hud.Activities.Rift;

/// <summary>What a click in the rift window asks for.</summary>
internal enum RiftWindowAction : byte
{
    None,
    TierDown,
    TierUp,
    Open,
    Agree,
    Decline,
    Close,
}

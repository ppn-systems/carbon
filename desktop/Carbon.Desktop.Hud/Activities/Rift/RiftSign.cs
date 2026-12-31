// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Activities.Rift;

/// <summary>The signs of what waits in a rift (ADR-189).</summary>
internal enum RiftSign : byte
{
    /// <summary>A monster room.</summary>
    Room = 0,

    /// <summary>The boss.</summary>
    Boss = 1,

    /// <summary>The clock.</summary>
    Clock = 2,
}

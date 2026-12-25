// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>What a plate remembers between frames: how visible it is and how long ago its actor attacked.</summary>
internal struct NameplateMemory
{
    public float Alpha;
    public float AttackHold;
    public uint Frame;
}

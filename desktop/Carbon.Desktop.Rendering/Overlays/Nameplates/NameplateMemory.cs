// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Overlays.Plates;

namespace Carbon.Desktop.Rendering.Overlays.Nameplates;

/// <summary>
/// What a plate remembers between frames: how visible it is, how long ago its actor attacked, the place it holds and the
/// glide to it.
/// </summary>
internal struct NameplateMemory
{
    public float Alpha;
    public float AttackHold;
    public uint Frame;
    public PlateSeat Seat;

    /// <summary>The glide to the place held.</summary>
    public PlateMove Move;

    /// <summary>What it showed when it was last wanted.</summary>
    public PlateContent Said;
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.Overlays;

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

    /// <summary>Where the glide to <see cref="Offset"/> started, from the own place.</summary>
    public Vector2 From;

    /// <summary>Where the plate is going, from the own place.</summary>
    public Vector2 Offset;

    /// <summary>Seconds the glide has run.</summary>
    public float Moving;
}

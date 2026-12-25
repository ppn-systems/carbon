// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.VectorArt.Animation.Poses.Arrivals;

/// <summary>Everything the picture of one arrival at one moment depends on.</summary>
/// <param name="Seconds">Since the birth.</param>
/// <param name="Duration">How long the arrival lasts.</param>
/// <param name="IsBoss">A boss is told by the ground first and comes larger.</param>
/// <param name="Radius">Half the width its body covers, in world units.</param>
/// <param name="Height">The height it is drawn at.</param>
/// <param name="Away">Unit direction from the nearest player to the newcomer: a leap comes from there.</param>
/// <param name="Flies">A flier comes down from above and does not land.</param>
/// <param name="Body">The colour of its body.</param>
/// <param name="Glint">The colour of its highlights.</param>
/// <param name="Ground">The tile under it.</param>
/// <param name="Seed">Its own chance.</param>
public readonly record struct ArrivalSubject(
    float Seconds,
    float Duration,
    bool IsBoss,
    float Radius,
    float Height,
    Vector2 Away,
    bool Flies,
    ColorRgba Body,
    ColorRgba Glint,
    ArrivalGround Ground,
    ulong Seed);

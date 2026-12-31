// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Animation.Motion;

/// <summary>How the weight of a build shows as it starts and stops.</summary>
/// <param name="StartSeconds">How long the body sinks and leans into the way as it sets off.</param>
/// <param name="StopSeconds">How long it leans back and settles as it halts.</param>
/// <param name="SinkPixels">Art pixels the body sinks; 0 for one that does not dip.</param>
/// <param name="StartLeanRadians">Lean into the way as it sets off, seen from the side.</param>
/// <param name="StopLeanRadians">Lean back as it halts, seen from the side.</param>
public readonly record struct BodyWeightProfile(
    float StartSeconds,
    float StopSeconds,
    float SinkPixels,
    float StartLeanRadians,
    float StopLeanRadians);

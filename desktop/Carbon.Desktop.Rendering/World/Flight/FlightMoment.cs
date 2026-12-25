// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Where everything of a flight stands at one moment (<see cref="FlightTimeline"/>).</summary>
/// <param name="Elapsed">Seconds since the flight began.</param>
/// <param name="BankPart">How far the bank of clouds has parted, 0 closed to 1 gone.</param>
/// <param name="BankAlpha">Opacity of the bank.</param>
/// <param name="BalloonHeight">The balloon's middle as a share of the window height from the top.</param>
/// <param name="Dip">Cells the balloon sinks before it climbs.</param>
/// <param name="Sway">Cells the balloon stands to the side.</param>
/// <param name="Lean">Cells the envelope leans.</param>
/// <param name="Rise">How far the land has come up, 0 below the window to 1 in place.</param>
/// <param name="IslandDrop">How far the island has come down, 0 above the window to 1 in place.</param>
/// <param name="CloudSeconds">Seconds the clouds have drifted; 0 when they stand.</param>
/// <param name="Sweep">How far the closing clouds have swept past, 0 not yet to 1 gone.</param>
/// <param name="FilmAlpha">Opacity of the whole film.</param>
/// <param name="CaptionShown">Opacity of the caption.</param>
/// <param name="CaptionRise">How far the caption stands from its place while it enters or leaves, 1 in place.</param>
internal readonly record struct FlightMoment(
    float Elapsed,
    float BankPart,
    float BankAlpha,
    float BalloonHeight,
    int Dip,
    int Sway,
    int Lean,
    float Rise,
    float IslandDrop,
    float CloudSeconds,
    float Sweep,
    float FilmAlpha,
    float CaptionShown,
    float CaptionRise);

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Flight.Backdrop;
using Carbon.Desktop.Rendering.World.Flight.Moments;

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>Where everything of a flight stands at one moment (<see cref="FlightTimeline"/>).</summary>
/// <param name="Bank">The opening bank.</param>
/// <param name="Vessel">The balloon.</param>
/// <param name="Land">The land below and the island above.</param>
/// <param name="Travel">Seconds of way the air has made past the balloon, slower as it arrives; 0 when nothing moves.</param>
/// <param name="End">The sweep and the fade.</param>
/// <param name="Caption">The caption.</param>
internal readonly record struct FlightMoment(
    BankMoment Bank, VesselMoment Vessel, LandMoment Land, float Travel, EndMoment End, CaptionMoment Caption);

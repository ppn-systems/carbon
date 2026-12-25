// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight;

/// <summary>The player's comfort and graphics choices a flight keeps.</summary>
/// <param name="ReduceMotion">The same pictures without parallax, dip, sway and sweep; the bank fades.</param>
/// <param name="ReduceFlashes">The burner burns steadily.</param>
/// <param name="Low">No parallax and no birds, the clouds of two depths only.</param>
internal readonly record struct FlightSettings(bool ReduceMotion = false, bool ReduceFlashes = false, bool Low = false);

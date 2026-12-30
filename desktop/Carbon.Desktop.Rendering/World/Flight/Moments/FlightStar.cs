// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Moments;

/// <summary>A star of a flight's night.</summary>
/// <param name="X">Column.</param>
/// <param name="Y">Row.</param>
/// <param name="Twinkles">Whether it brightens and dims.</param>
internal readonly record struct FlightStar(int X, int Y, bool Twinkles);

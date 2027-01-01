// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Actors.Clouds;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>What the cloud of a flyer is read from and drawn with, which every presenter of a figure holds together.</summary>
/// <param name="Riders">Who flies, and where their clouds are.</param>
/// <param name="Painter">Draws them.</param>
internal readonly record struct CloudTrack(FlightClouds Riders, FlightCloudPainter Painter);

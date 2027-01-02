// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.World.Actors.Clouds;

namespace Carbon.App.Rendering.World.Actors;

/// <summary>What a figure off the ground is read from and drawn with, which every presenter of a figure holds together.</summary>
/// <param name="Motion">Where each figure is in its jump.</param>
/// <param name="Dust">The dust of the ground they leave and land on.</param>
/// <param name="Riders">Who flies, and where their clouds are.</param>
/// <param name="Clouds">Draws the clouds.</param>
internal readonly record struct AirTrack(JumpMotionTracker Motion, JumpDustVfx Dust, FlightClouds Riders, FlightCloudPainter Clouds);

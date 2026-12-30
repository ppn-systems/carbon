// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;

namespace Carbon.Desktop.Audio.Environment;

/// <summary>The hero's line in the water.</summary>
/// <param name="View">The line.</param>
/// <param name="Bobber">Float position in world pixels, meaningful while the line is out.</param>
/// <param name="LandsAfter">Seconds from a cast until its float is seen on the water.</param>
/// <param name="BreaksAfter">Seconds from a catch until the fish is seen to break the water.</param>
/// <param name="Slipping">In a contest, whether the fish is off the zone.</param>
public readonly record struct WaterLine(FishingView View, Vector2 Bobber, float LandsAfter, float BreaksAfter, bool Slipping = false);

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;

namespace Carbon.Desktop.Rendering.VectorArt.Characters;

/// <summary>The pulsing focus ring at a staff head during a cast (world units).</summary>
/// <param name="Focus">Ring centre.</param>
/// <param name="RingRadius">Ring radius.</param>
/// <param name="CoreRadius">Filled core radius.</param>
/// <param name="Alpha">Ring and core alpha.</param>
internal readonly record struct StaffFocusPose(Vector2 Focus, float RingRadius, float CoreRadius, byte Alpha);

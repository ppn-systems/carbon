// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Flight.Balloon;

/// <summary>A row of equal cells of the balloon, measured from the middle of the basket's foot (up is negative).</summary>
/// <param name="X">First column.</param>
/// <param name="Y">Row.</param>
/// <param name="Length">How many cells.</param>
/// <param name="Material">What they are made of.</param>
/// <param name="Value">Shade, middle or light: 0, 1 or 2.</param>
internal readonly record struct BalloonRun(sbyte X, sbyte Y, byte Length, BalloonMaterial Material, byte Value);

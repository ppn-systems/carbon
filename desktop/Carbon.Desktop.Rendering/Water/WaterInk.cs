// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Water;

/// <summary>The colours of the marks on the water (docs/art/look.md, "Water").</summary>
internal static class WaterInk
{
    /// <summary>Foam where a body meets the water, its rings and its bubbles.</summary>
    public static ColorRgba Foam { get; } = new(207, 227, 238, 255);

    /// <summary>Light moving on the bed, seen by a diver.</summary>
    public static ColorRgba BedLight { get; } = new(159, 214, 224, 255);

    /// <summary>The moon on the sea.</summary>
    public static ColorRgba Moon { get; } = new(127, 156, 224, 255);
}

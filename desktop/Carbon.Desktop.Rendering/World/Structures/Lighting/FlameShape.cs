// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Structures.Lighting;

/// <summary>The fires <see cref="PixelFlame"/> can draw, by their size in cells.</summary>
internal enum FlameShape : byte
{
    /// <summary>The open fire of a camp: 10 by 16 cells.</summary>
    Campfire,

    /// <summary>The head of a torch: 5 by 8 cells.</summary>
    Torch,

    /// <summary>The fire in a hearth, a furnace mouth or under a pot: 6 by 4 cells.</summary>
    Hearth,

    /// <summary>The tall torch of a rift room: 8 by 12 cells.</summary>
    RiftTorch,
}

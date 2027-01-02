// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.Common.Mines;

/// <summary>The four kinds of place under the ground; <see cref="None"/> is everything under the sky.</summary>
internal enum UndergroundPlace : byte
{
    /// <summary>Not under the ground.</summary>
    None = 0,

    /// <summary>A cavern.</summary>
    Cave,

    /// <summary>The great hall around a warden and their chest.</summary>
    Crypt,

    /// <summary>A room of a party rift.</summary>
    RiftRoom,

    /// <summary>The underworld, whose regions each have their own air and rock (ADR-227).</summary>
    Deep,

    /// <summary>A floor of the challenge tower.</summary>
    TowerArena,
}

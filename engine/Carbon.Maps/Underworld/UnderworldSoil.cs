// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Underworld;

/// <summary>What the ground of one tile of the underworld is.</summary>
internal enum UnderworldSoil : byte
{
    /// <summary>Open floor off the ways.</summary>
    Floor,

    /// <summary>A way or a landing: level, dry, free of rock and of lava (ADR-227 D5).</summary>
    Way,

    Rock,

    ShallowWater,

    DeepWater,

    /// <summary>Solid ground: nothing stands or lies on it. Who can swim walks into it and burns (ADR-227 D8).</summary>
    Lava,
}

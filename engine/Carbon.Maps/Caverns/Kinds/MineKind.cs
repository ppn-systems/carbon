// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Caverns.Kinds;

/// <summary>Which of the five mines lies under a land (ADR-194 D3).</summary>
public enum MineKind : byte
{
    /// <summary>Under plains, forests, blossom woods and savanna.</summary>
    Stone = 0,

    /// <summary>Under tundra and alpine peaks.</summary>
    Frost = 1,

    /// <summary>Under dunes and mesas.</summary>
    Sand = 2,

    /// <summary>Under swamp and jungle.</summary>
    Bog = 3,

    /// <summary>Under the ashland.</summary>
    Ember = 4,
}

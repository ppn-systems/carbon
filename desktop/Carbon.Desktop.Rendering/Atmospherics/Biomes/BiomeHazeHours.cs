// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics.Biomes;

/// <summary>When a biome group's haze hangs in the air.</summary>
public enum BiomeHazeHours : byte
{
    /// <summary>No haze.</summary>
    Never = 0,

    /// <summary>All day.</summary>
    Always = 1,

    /// <summary>From 04:00 to 08:00 and at night.</summary>
    DawnAndNight = 2,

    /// <summary>Around noon.</summary>
    Noon = 3,
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Terrain.Marks;

/// <summary>What the sky does to a place of the baked ground; the band of a vertex's mark.</summary>
internal enum SkyReach
{
    /// <summary>The sky does not reach it: under a roof, open water, a cliff face or a wall front in a snow land.</summary>
    Sheltered = 0,

    /// <summary>Rain wets it.</summary>
    Wets = 1,

    /// <summary>Sand: rain soaks it and it dries twice as fast.</summary>
    Soaks = 2,

    /// <summary>Snow covers it.</summary>
    Snows = 3,

    /// <summary>The top of something that stands in a snow land: snow lies there in clumps, with no sheet under them.</summary>
    Tops = 4,

    /// <summary>A floor under the open sky, paving or a deck: rain wets it and it shines.</summary>
    Paved = 5,
}

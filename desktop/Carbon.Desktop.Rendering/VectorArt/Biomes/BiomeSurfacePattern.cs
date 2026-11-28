// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Biomes;

/// <summary>How a biome's bare-ground colour varies across the world (the <c>surface.pattern</c> of a biome blueprint).</summary>
public enum BiomeSurfacePattern : byte
{
    /// <summary>Soft low-frequency patches between the colour stops (meadows, forest floor).</summary>
    Patches = 0,

    /// <summary>Asymmetric dune ridges: long lit windward slopes and short shaded lee faces (stops: lee, mid, crest).</summary>
    Dunes = 1,

    /// <summary>Sedimentary bands along warped contours, cycling through every colour stop.</summary>
    Strata = 2,

    /// <summary>Wind-stretched snow drifts between the stops (hollow to crest).</summary>
    Drifts = 3,

    /// <summary>Patches with dark accent pools (peat bogs).</summary>
    Peat = 4,

    /// <summary>Patches broken by accent-coloured bare rock.</summary>
    Rock = 5,

    /// <summary>Water: gentle mid-frequency shimmer between the stops.</summary>
    Water = 6,
}

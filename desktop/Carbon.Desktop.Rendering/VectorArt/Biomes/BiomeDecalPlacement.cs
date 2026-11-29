// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Biomes;

/// <summary>Where a decal layer may be stamped.</summary>
public enum BiomeDecalPlacement : byte
{
    /// <summary>On any tile of the biome.</summary>
    Any = 0,

    /// <summary>Only on tiles with no water around them.</summary>
    Dry = 1,

    /// <summary>Only on tiles touching water (banks, beaches, shallows by the shore).</summary>
    Shore = 2,
}

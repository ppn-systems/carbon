// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Landmarks;

/// <summary>Kinds of generated points of interest. Only functional POIs exist in the world.</summary>
public enum PointOfInterestType : byte
{
    /// <summary>No point of interest.</summary>
    None = 0,

    /// <summary>Farming village on flat, fertile lowland a short walk from a river.</summary>
    RiverVillage = 1,

    /// <summary>Shrine on a mountain summit (ShrineKeeper sanctuary).</summary>
    MountainShrine = 3,

    /// <summary>Adobe village beside a river crossing the desert (an oasis settlement).</summary>
    DesertVillage = 5,

    /// <summary>Log-cabin village on frozen tundra near water.</summary>
    SnowVillage = 6,

    /// <summary>Stilt-house village in a misty swamp.</summary>
    SwampVillage = 7,
}

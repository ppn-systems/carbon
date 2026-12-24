// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.Atmospherics;

/// <summary>Biomes that share one light and air (<see cref="BiomeMoods"/>).</summary>
public enum BiomeMoodGroup : byte
{
    /// <summary>Plains, savanna and coast: neutral, the reference every other group is judged against.</summary>
    Plains = 0,

    /// <summary>Woods and jungle: deep green.</summary>
    Forest = 1,

    /// <summary>Swamp: green, washed out, ground haze at dawn and at night.</summary>
    Swamp = 2,

    /// <summary>Desert and mesa: warm, a light heat haze at noon.</summary>
    Desert = 3,

    /// <summary>Tundra and alpine: cold blue, brighter.</summary>
    Cold = 4,

    /// <summary>Volcanic ashland: red-brown and dark, ember haze.</summary>
    Ashland = 5,
}

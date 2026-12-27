// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.VectorArt;

/// <summary>Where on a house a thing is kept.</summary>
public enum HouseThingPlace : byte
{
    /// <summary>Against the front wall, in a box as high as the front with the ground at its foot.</summary>
    Wall,

    /// <summary>On a flat clay roof.</summary>
    Deck,
}

/// <summary>Who lives in a house.</summary>
[Flags]
public enum HouseUses
{
    /// <summary>Nobody.</summary>
    None = 0,

    /// <summary>A household.</summary>
    Home = 1,

    /// <summary>A smith.</summary>
    Smithy = 2,

    /// <summary>A trader.</summary>
    Shop = 4,
}

/// <summary>What the front wall of a house is made of.</summary>
[Flags]
public enum HouseWalls
{
    /// <summary>No wall.</summary>
    None = 0,

    /// <summary>Plaster between timber.</summary>
    Plaster = 1,

    /// <summary>Laid stone.</summary>
    Stone = 2,

    /// <summary>Clay.</summary>
    Clay = 4,
}

/// <summary>
/// A small drawing of something a household keeps, loaded from <c>houses/*.cvg.json</c>: flat rectangles only, so each is
/// one quad.
/// </summary>
/// <param name="Id">Canonical identifier.</param>
/// <param name="Place">Where it is kept.</param>
/// <param name="Homes">Who keeps it.</param>
/// <param name="Walls">The walls it is kept against or above.</param>
/// <param name="Shapes">Its rectangles in world pixels from the upper left corner of its box.</param>
/// <param name="Width">The width of its box in world pixels.</param>
public sealed record CompiledHouseArt(
    string Id, HouseThingPlace Place, HouseUses Homes, HouseWalls Walls, CompiledVectorShape[] Shapes, float Width);

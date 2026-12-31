// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.VectorArt.Compiled;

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

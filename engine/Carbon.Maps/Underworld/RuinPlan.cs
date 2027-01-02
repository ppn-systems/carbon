// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Underworld;

/// <summary>
/// What a client needs of the plan of one ruin to lay its floor and light it, all in world tiles and already mirrored.
/// </summary>
/// <param name="Left">West column of the footprint: the rows the plan is drawn from, without the yard.</param>
/// <param name="Top">North row of the footprint.</param>
/// <param name="Width">Tiles of the footprint from west to east.</param>
/// <param name="Height">Tiles of the footprint from north to south.</param>
/// <param name="FocusX">The tile the floor runs towards: the hearth, the bowl, the fire or the middle of the court.</param>
/// <param name="FocusY">The row of that tile.</param>
/// <param name="OpeningX">The tile of the opening a path leads from.</param>
/// <param name="OpeningY">The row of that tile.</param>
/// <param name="Fallen">The side the building fell to; its blocks lie there.</param>
/// <param name="Mirrored">Whether the plan is laid east for west.</param>
public readonly record struct RuinPlan(
    int Left, int Top, int Width, int Height, int FocusX, int FocusY, int OpeningX, int OpeningY, RuinSide Fallen, bool Mirrored);

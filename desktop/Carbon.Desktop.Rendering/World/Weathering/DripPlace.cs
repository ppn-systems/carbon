// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Rendering.World.Weathering;

/// <summary>A place water drips from, and the ground it drips to.</summary>
/// <param name="X">The world x of the drop.</param>
/// <param name="From">The line it leaves: an eave or the lower edge of a crown.</param>
/// <param name="To">The ground it lands on.</param>
/// <param name="DriesIn">Seconds after the rain at which the place drips no more.</param>
/// <param name="Seed">What makes its timing its own.</param>
internal readonly record struct DripPlace(float X, float From, float To, float DriesIn, uint Seed);

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Underworld;

/// <summary>
/// The small record of one cell of the underworld: its hub and the four ways from the hub to its gates (ADR-227 D5).
/// </summary>
/// <param name="HasAscent">Whether the hub is the foot of a mine's shaft.</param>
/// <param name="HubX">World tile X of the hub.</param>
/// <param name="HubY">World tile Y of the hub.</param>
/// <param name="Ways">The ways to the gates: west, east, north and south.</param>
internal readonly record struct UnderworldCell(bool HasAscent, int HubX, int HubY, UnderworldWay[] Ways);

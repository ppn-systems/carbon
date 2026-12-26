// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>Who outside a <see cref="BuildingGrid"/> hears of its changes. A chunk import tells nobody.</summary>
/// <param name="Changed">A piece came, went or changed; an empty tile when nothing stands there.</param>
/// <param name="Joined">A wall beside a changed tile joins other sides.</param>
/// <param name="NoRoofChanged">A tile was marked or cleared as open to the sky.</param>
public readonly record struct PieceListeners(
    Action<int, int, StructureTile>? Changed,
    Action<int, int, WallConnectivityMask>? Joined,
    Action<int, int, bool>? NoRoofChanged)
{
    /// <summary>Gets the listeners of a grid nothing outside follows.</summary>
    public static PieceListeners None => default;
}

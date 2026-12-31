// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>What a click on the way banner does with the world map.</summary>
/// <remarks>
/// No move was right: the world map is a window, and the elements that click through to it stand below the windows.
/// </remarks>
internal interface IWorldMapOpener
{
    /// <summary>Opens the world map.</summary>
    void OpenWorldMapModal(IWorldReadModel world);

    /// <summary>Puts the map's middle on <paramref name="tile"/>.</summary>
    void CentreOn(Vector2 tile);
}

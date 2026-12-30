// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>What a click on the way banner does with the world map.</summary>
internal interface IWorldMapOpener
{
    /// <summary>Opens the world map.</summary>
    void OpenWorldMapModal(IWorldReadModel world);

    /// <summary>Puts the map's middle on <paramref name="tile"/>.</summary>
    void CentreOn(Vector2 tile);
}

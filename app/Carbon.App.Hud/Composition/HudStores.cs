// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.Configuration;
using Carbon.App.Abstractions.Configuration.Profiles;

namespace Carbon.App.Hud.Composition;

/// <summary>What the HUD reads from and writes to: the player's files and the resources.</summary>
/// <param name="MapsDirectory">The folder of the player's maps; <see cref="string.Empty"/> stores nothing.</param>
/// <param name="Resources">Where the resources may lie.</param>
/// <param name="Files">The player's settings and heroes; kept in memory only when <see langword="null"/>.</param>
public sealed record HudStores(string MapsDirectory, ResourceRoots Resources, PlayerFiles? Files = null)
{
    /// <summary>The same over the places the machine was searched for before they were handed in.</summary>
    public HudStores(string mapsDirectory, PlayerFiles? files = null)
        : this(mapsDirectory, ResourcePathLocator.Machine(), files)
    {
    }
}

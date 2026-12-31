// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Profiles;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>Where the HUD keeps what is the player's.</summary>
/// <param name="MapsDirectory">The folder of the player's maps; <see cref="string.Empty"/> stores nothing.</param>
/// <param name="Files">The player's settings and heroes; kept in memory only when <see langword="null"/>.</param>
public sealed record HudStores(string MapsDirectory, PlayerFiles? Files = null);

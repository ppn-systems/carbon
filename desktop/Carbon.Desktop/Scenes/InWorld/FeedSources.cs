// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Scenes.InWorld;

/// <summary>Where the session's feeds come from.</summary>
/// <param name="Terrain">The chunks that have changed.</param>
/// <param name="Events">The notices that wait.</param>
internal readonly record struct FeedSources(IWorldTerrainView Terrain, ICombatEventFeed Events);

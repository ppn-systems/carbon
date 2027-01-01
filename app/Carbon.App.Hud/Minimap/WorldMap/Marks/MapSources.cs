// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.World.Social;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.Markers;

namespace Carbon.App.Hud.Minimap.WorldMap.Marks;

/// <summary>Everything the marks of the World Map come from.</summary>
internal readonly record struct MapSources(
    ExploredChunks Chunks,
    MapPins Pins,
    WayMarker Way,
    WorldMapUiState State,
    IReadOnlyList<PartyPingView> Pings,
    PartyView? Party);

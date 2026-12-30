// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;

namespace Carbon.Desktop.Hud.Minimap.WorldMap.Marks;

/// <summary>Everything the marks of the World Map come from.</summary>
internal readonly record struct MapSources(
    IWorldReadModel World,
    ExploredChunks Chunks,
    MapPins Pins,
    WayMarker Way,
    WorldMapUiState State,
    IReadOnlyList<PartyPingView> Pings,
    PartyView? Party);

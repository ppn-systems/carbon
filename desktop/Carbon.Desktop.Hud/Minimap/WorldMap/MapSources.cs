// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.Ports;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>Everything the marks of the World Map come from.</summary>
internal readonly record struct MapSources(
    IWorldReadModel World,
    ExploredChunks Chunks,
    MapPins Pins,
    WayMarker Way,
    WorldMapUiState State,
    IReadOnlyList<PartyPingView> Pings,
    PartyView? Party);

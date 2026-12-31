// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>What the minimap element draws and opens: the radar, the explored land under it and the world map behind it.</summary>
internal readonly record struct MinimapParts(MinimapRadarWidget Widget, WorldExplorationTracker Exploration, IWorldMapOpener Opener);

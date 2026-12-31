// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Construction;
using Carbon.Maps.Building.Structures;

namespace Carbon.Maps.Building;

/// <summary>The construction site covering a tile: its anchor, its state and the piece it is for.</summary>
internal readonly record struct ResolvedSite(int AnchorX, int AnchorY, ConstructionSite Site, StructureDefinition Definition);

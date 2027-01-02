// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Caverns.Hidden;
using Carbon.Maps.Caverns.Motherlodes;

namespace Carbon.Maps.Caverns;

/// <summary>What a mine may or may not have: its motherlode, its shaft further down and its hidden chamber.</summary>
internal readonly record struct CavernPocketFinds(
    MotherlodeSite? Motherlode,
    (int TileX, int TileY)? DeepShaft,
    HiddenChamberSite? Chamber);

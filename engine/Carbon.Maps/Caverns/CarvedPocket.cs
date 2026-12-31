// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Maps.Caverns;

/// <summary>A carved pocket: the cave mouth it lies under, its floor and the chambers it was carved to.</summary>
internal readonly record struct CarvedPocket(CaveEntranceSite Site, CavernFloor Floor, CavernLayout Layout);

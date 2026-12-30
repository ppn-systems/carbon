// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Audio.Tracking;

/// <summary>What lies ready in the furnace whose window is open.</summary>
/// <param name="TileX">World tile X of the furnace.</param>
/// <param name="TileY">World tile Y of the furnace.</param>
/// <param name="Count">Pieces in its output.</param>
public readonly record struct FurnaceOutput(int TileX, int TileY, int Count);

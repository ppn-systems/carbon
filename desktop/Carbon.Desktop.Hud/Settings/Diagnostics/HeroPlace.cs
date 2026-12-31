// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Settings.Diagnostics;

/// <summary>Where the hero stands.</summary>
/// <param name="TileX">The tile's column.</param>
/// <param name="TileY">The tile's row.</param>
/// <param name="BiomeKey">The localization key of the biome.</param>
internal readonly record struct HeroPlace(int TileX, int TileY, string BiomeKey);

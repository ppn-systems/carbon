// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.App.Rendering.Composition.Passes;

/// <summary>The charge in hand as it would lie on the aimed tile (ADR-229 D3); <c>default</c> shows nothing.</summary>
/// <param name="IsShown">Whether there is anything to show.</param>
/// <param name="IsRefused">Whether the tile takes none, or the server would keep the charge in the hand.</param>
/// <param name="TileX">The aimed tile column.</param>
/// <param name="TileY">The aimed tile row.</param>
/// <param name="ReachTiles">The radius of its blast in tiles.</param>
public readonly record struct ChargeAim(bool IsShown, bool IsRefused, int TileX, int TileY, float ReachTiles);

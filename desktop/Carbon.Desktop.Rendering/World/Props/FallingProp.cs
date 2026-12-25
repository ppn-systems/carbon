// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Props;

namespace Carbon.Desktop.Rendering.World.Props;

/// <summary>A prop that is gone from the map and still on its way out of the picture.</summary>
/// <param name="Prop">The prop as it was before the last blow.</param>
/// <param name="TileX">World tile.</param>
/// <param name="TileY">World tile.</param>
/// <param name="Kind">How it leaves.</param>
/// <param name="Side">-1 falls to the left, 1 to the right.</param>
/// <param name="Age">Seconds since the last blow.</param>
internal readonly record struct FallingProp(MapProp Prop, int TileX, int TileY, PropFallKind Kind, int Side, float Age);

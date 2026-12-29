// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Fishing;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Where a cast stands, as this client has followed it.</summary>
/// <param name="Before">The phase before the last report.</param>
/// <param name="Now">The phase the server last reported.</param>
/// <param name="Age">Seconds since that report.</param>
/// <param name="TileX">Water tile X of the float.</param>
/// <param name="TileY">Water tile Y of the float.</param>
/// <param name="ItemId">The fish of a catch.</param>
/// <param name="Size">The size of the fish of a catch.</param>
internal readonly record struct CastReport(
    FishingPhase Before, FishingPhase Now, float Age, int TileX, int TileY, uint ItemId, FishSize Size = FishSize.None);

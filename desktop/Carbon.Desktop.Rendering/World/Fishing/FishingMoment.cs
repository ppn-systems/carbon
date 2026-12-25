// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Desktop.Rendering.World.Fishing;

/// <summary>Where the own cast stands, as this client has followed it.</summary>
/// <param name="Phase">The phase the server last reported.</param>
/// <param name="Age">Seconds since that report.</param>
/// <param name="OutAge">Seconds since the line went out, or negative without a line.</param>
/// <param name="TileX">Water tile X of the float.</param>
/// <param name="TileY">Water tile Y of the float.</param>
/// <param name="ItemId">The fish of a catch.</param>
internal readonly record struct FishingMoment(FishingPhase Phase, float Age, float OutAge, int TileX, int TileY, uint ItemId);

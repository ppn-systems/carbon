// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Parties;

namespace Carbon.Desktop.Abstractions.World.Parties;

/// <summary>A party member's ping on the local player's world (ADR-122 D5).</summary>
/// <param name="SenderName">Who pinged.</param>
/// <param name="TileX">Tile X.</param>
/// <param name="TileY">Tile Y.</param>
/// <param name="Kind">What it says.</param>
/// <param name="Received">When it arrived, as a timestamp of the session's clock.</param>
public sealed record PartyPingView(string SenderName, int TileX, int TileY, PartyPingKind Kind, long Received);

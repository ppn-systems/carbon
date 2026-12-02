// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Desktop.Abstractions.World.PlayerTrade;

/// <summary>A trade request waiting for this player's answer (ADR-059).</summary>
/// <param name="RequesterNetworkId">Network id of the requesting player.</param>
/// <param name="RequesterName">Character name of the requesting player.</param>
/// <param name="ReceivedAt">Client time the request arrived.</param>
/// <param name="ExpiresAt">Client time the request expires.</param>
public sealed record PlayerTradeInviteView(ulong RequesterNetworkId, string RequesterName, DateTimeOffset ReceivedAt, DateTimeOffset ExpiresAt);

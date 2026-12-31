// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.World.Commerce.Trading;

/// <summary>A trade request as the invited player receives it (ADR-059).</summary>
/// <param name="RequesterNetworkId">Network id of the requesting player.</param>
/// <param name="RequesterName">Character name of the requesting player.</param>
/// <param name="ExpiresInSeconds">Seconds until the request expires.</param>
public readonly record struct PlayerTradeInviteSnapshot(ulong RequesterNetworkId, string RequesterName, byte ExpiresInSeconds);

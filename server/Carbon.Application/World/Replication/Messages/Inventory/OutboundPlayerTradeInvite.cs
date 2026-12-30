// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.World.Commerce.Trading;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>A queued <c>PlayerTradeInvitedEvent</c> for the invited player (ADR-059).</summary>
/// <param name="ConnectionId">The invited player's connection.</param>
/// <param name="Invite">The request.</param>
internal readonly record struct OutboundPlayerTradeInvite(ulong ConnectionId, PlayerTradeInviteSnapshot Invite);

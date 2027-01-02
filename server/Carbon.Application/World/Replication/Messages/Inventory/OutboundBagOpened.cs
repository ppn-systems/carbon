// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Bags;

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>What a player's opened bag gave (ADR-230 D7).</summary>
internal readonly record struct OutboundBagOpened(ulong ConnectionId, ushort BagItemId, ItemBagDropWire[] Drops, ushort[] Passing);

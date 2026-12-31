// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages.Inventory;

internal readonly record struct OutboundWalletSync(ulong ConnectionId, long Gold, long Diamonds, ulong Sequence);

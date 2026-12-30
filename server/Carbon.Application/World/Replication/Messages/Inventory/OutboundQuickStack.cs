// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Replication.Messages.Inventory;

/// <summary>How many items a quick stack moved (ADR-123).</summary>
internal readonly record struct OutboundQuickStack(ulong ConnectionId, int Moved);

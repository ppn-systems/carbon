// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Messages.Combat;

/// <summary>The owner's status effect list (ADR-029 D9), a slice of <see cref="OutboundBatch.StatusEntries"/>.</summary>
internal readonly record struct OutboundStatusSync(ulong ConnectionId, int Offset, int Count);

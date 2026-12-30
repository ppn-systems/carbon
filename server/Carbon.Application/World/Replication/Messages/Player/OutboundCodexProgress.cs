// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Adventures.Codex;

namespace Carbon.Application.World.Replication.Messages.Player;

internal readonly record struct OutboundCodexProgress(
    ulong ConnectionId,
    CodexProgressKind Kind,
    ushort TargetId,
    uint NewCount,
    ushort[] UnlockedDropItemIds);

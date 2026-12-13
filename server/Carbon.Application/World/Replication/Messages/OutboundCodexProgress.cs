// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items;

namespace Carbon.Application.World.Replication.Messages;

internal readonly record struct OutboundCodexProgress(
    ulong ConnectionId,
    CodexProgressKind Kind,
    ushort TargetId,
    uint NewCount,
    ulong UnlockedTitleMask,
    ushort NewlyUnlockedTitleId);

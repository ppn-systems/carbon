// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;

namespace Carbon.Application.World.Hosting;

/// <summary>Queues a system notice for one connection, sent with the tick. Call under the world lock.</summary>
internal interface ISystemNotices
{
    void Queue(ulong connectionId, SystemNoticeKind kind, string[] args);
}

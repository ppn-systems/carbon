// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.World.Players.Ports;

/// <summary>A notice the server queues to one player. Call under the world lock.</summary>
internal interface IPlayerNotices
{
    /// <summary>Queues the notice for the connection.</summary>
    void QueueSystemNoticeLocked(ulong connectionId, SystemNoticeKind kind, string[] args);
}

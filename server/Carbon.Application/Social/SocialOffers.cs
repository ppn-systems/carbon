// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social;

namespace Carbon.Application.Social;

/// <summary>
/// Accept/Decline offers from one player to another. A player who blocked the sender never sees the offer, and the
/// sender is not told (ADR-060 D3).
/// </summary>
internal sealed class SocialOffers(SocialState state, IChatBlockList? blocks)
{
    public void Offer(
        ulong targetConnectionId, string senderName, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> answer, params string[] args)
    {
        if (blocks?.IsBlocking(targetConnectionId, senderName) != true)
        {
            _ = state.Notices.Offer(targetConnectionId, kind, lifetime, answer, args);
        }
    }
}

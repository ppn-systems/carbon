// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Social.State;

/// <summary>
/// Accept/Decline offers from one player to another. A player who blocked the sender never sees the offer, and the
/// sender is not told (ADR-060 D3).
/// </summary>
internal sealed class SocialOffers(SocialState state, IChatBlockList? blocks)
{
    /// <summary>Gets whether the target blocked the sender, and so sees no offer of theirs.</summary>
    public bool IsHidden(ulong targetConnectionId, string senderName) => blocks?.IsBlocking(targetConnectionId, senderName) == true;

    public void Offer(
        ulong targetConnectionId, string senderName, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> answer, params string[] args)
    {
        if (!this.IsHidden(targetConnectionId, senderName))
        {
            _ = state.Notices.Offer(targetConnectionId, kind, lifetime, answer, args);
        }
    }
}

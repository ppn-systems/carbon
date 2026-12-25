// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using Carbon.Abstractions.Chat;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>
/// The invitations of a world on their way into chat: added under the world lock, sent after the tick's dispatch, outside
/// it (ADR-059 D10, ADR-084 D1).
/// </summary>
internal sealed class ChatInvitations
{
    private readonly ConcurrentQueue<ChatInvitation> _waiting = new();

    /// <summary>Keeps an invitation for the next <see cref="Send"/>.</summary>
    public void Add(in ChatInvitation invitation) => _waiting.Enqueue(invitation);

    /// <summary>
    /// Sends the waiting invitations; a world without chat drops them. An answer is queued like a click on the notice.
    /// </summary>
    public void Send(ISystemNoticeService? notices)
    {
        while (_waiting.TryDequeue(out ChatInvitation invitation))
        {
            if (notices is null)
            {
                continue;
            }

            // Copied, so the callback holds this invitation and not the loop's variable.
            ChatInvitation sent = invitation;
            _ = notices.Offer(
                sent.TargetConnectionId,
                sent.Kind,
                TimeSpan.FromSeconds(sent.Seconds),
                accept => sent.Answer(sent.TargetConnectionId, sent.RequesterNetworkId, accept),
                sent.RequesterName);
        }
    }
}

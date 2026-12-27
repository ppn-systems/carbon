// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Chat;
using Carbon.Application.Social;
using Carbon.Contracts.Social.Chat;

namespace Carbon.Application.Chat;

/// <summary>What an operator does to chat (ADR-065): mute, unmute and a server announcement line.</summary>
public sealed class ChatModerator : IChatModerationService
{
    private readonly ChatRoster _roster;
    private readonly ChatModerationBook _moderation;
    private readonly IChatOutboundSink _sink;
    private readonly Func<ulong> _currentTick;
    private readonly TimeProvider _time;

    internal ChatModerator(ChatRoster roster, ChatModerationBook moderation, IChatOutboundSink sink, Func<ulong> currentTick, TimeProvider time)
    {
        _roster = roster;
        _moderation = moderation;
        _sink = sink;
        _currentTick = currentTick;
        _time = time;
    }

    /// <inheritdoc/>
    public async Task<bool> MutePlayerAsync(string characterName, TimeSpan duration, CancellationToken ct = default)
    {
        if (!_roster.TryFind(characterName, out ChatMember? member))
        {
            return false;
        }

        DateTimeOffset until = _time.GetUtcNow() + (duration <= TimeSpan.Zero ? TimeSpan.FromMinutes(10) : duration);
        member.Moderation.Mute(until);
        await _moderation.SaveAsync(member.Moderation).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> UnmutePlayerAsync(string characterName, CancellationToken ct = default)
    {
        if (!_roster.TryFind(characterName, out ChatMember? member))
        {
            return false;
        }

        member.Moderation.Unmute();
        await _moderation.SaveAsync(member.Moderation).ConfigureAwait(false);
        return true;
    }

    /// <inheritdoc/>
    public void BroadcastAnnouncement(string senderName, string message)
    {
        string cleanSender = SocialState.ShortName(senderName);
        if (cleanSender.Length == 0)
        {
            cleanSender = "SERVER";
        }

        string cleanText = (message ?? string.Empty).Trim();
        if (cleanText.Length == 0)
        {
            return;
        }

        if (cleanText.Length > ChatLimits.MaxTextLength)
        {
            cleanText = cleanText[..ChatLimits.MaxTextLength];
        }

        ulong[] recipients = ArrayPool<ulong>.Shared.Rent(Math.Max(16, _roster.Count + 4));
        int count = 0;
        try
        {
            foreach (KeyValuePair<ulong, ChatMember> kv in _roster.Members)
            {
                if (count == recipients.Length)
                {
                    ulong[] grown = ArrayPool<ulong>.Shared.Rent(recipients.Length * 2);
                    recipients.AsSpan(0, count).CopyTo(grown);
                    ArrayPool<ulong>.Shared.Return(recipients);
                    recipients = grown;
                }

                recipients[count++] = kv.Key;
            }

            if (count > 0)
            {
                _sink.SendChatMessageEvent(recipients.AsSpan(0, count), ChatChannel.World, 0UL, $"[{cleanSender}]", cleanText, _currentTick(), isOutgoing: false);
            }
        }
        finally
        {
            ArrayPool<ulong>.Shared.Return(recipients);
        }
    }
}

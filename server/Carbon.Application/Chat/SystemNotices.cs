// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Buffers;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Application.Chat;

/// <summary>The system lines of the server (ADR-058 D9): notices, announcements and lines that carry an offer.</summary>
public sealed class SystemNotices : ISystemNoticeService
{
    private readonly ChatRoster _roster;
    private readonly ChatOffers _offers;
    private readonly IChatOutboundSink _sink;
    private readonly Func<ulong> _currentTick;

    internal SystemNotices(ChatRoster roster, ChatOffers offers, IChatOutboundSink sink, Func<ulong> currentTick)
    {
        _roster = roster;
        _offers = offers;
        _sink = sink;
        _currentTick = currentTick;
    }

    /// <inheritdoc/>
    public void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args)
    {
        if (_roster.TryGet(connectionId, out ChatMember? member))
        {
            this.Tell(member, kind, args);
        }
    }

    /// <inheritdoc/>
    public void Announce(string text)
    {
        if (!ChatTextSanitizer.TryClean(text, ChatLimits.MaxNoticeArgLength, out string clean))
        {
            return;
        }

        ulong[] recipients = ArrayPool<ulong>.Shared.Rent(Math.Max(1, _roster.Count));
        try
        {
            int count = 0;
            foreach (KeyValuePair<ulong, ChatMember> kvp in _roster.Members)
            {
                if (count == recipients.Length)
                {
                    break;
                }

                recipients[count++] = kvp.Key;
            }

            if (count > 0)
            {
                _sink.SendSystemNoticeEvent(recipients.AsSpan(0, count), SystemNoticeKind.Announcement, [clean], 0U, _currentTick());
            }
        }
        finally
        {
            ArrayPool<ulong>.Shared.Return(recipients);
        }
    }

    /// <inheritdoc/>
    public uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args)
    {
        ArgumentNullException.ThrowIfNull(onAnswer);
        if (!_roster.TryGet(connectionId, out ChatMember? member))
        {
            return 0U;
        }

        uint id = _offers.Open(connectionId, kind, lifetime, onAnswer);
        _sink.SendSystemNoticeEvent([member.ConnectionId], kind, ClampArgs(args), id, _currentTick());
        return id;
    }

    /// <summary>Sends a notice to a member the caller already holds.</summary>
    internal void Tell(ChatMember member, SystemNoticeKind kind, params string[] args) =>
        _sink.SendSystemNoticeEvent([member.ConnectionId], kind, ClampArgs(args), 0U, _currentTick());

    private static string[] ClampArgs(string[]? args)
    {
        if (args is null || args.Length == 0)
        {
            return [];
        }

        int count = Math.Min(args.Length, ChatLimits.MaxNoticeArgs);
        string[] clamped = new string[count];
        for (int i = 0; i < count; i++)
        {
            string a = args[i] ?? string.Empty;
            clamped[i] = a.Length > ChatLimits.MaxNoticeArgLength ? a[..ChatLimits.MaxNoticeArgLength] : a;
        }

        return clamped;
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Contracts.Social.Notices;
using Carbon.Desktop.Abstractions.Chat;

namespace Carbon.Desktop.Hud.Chat.Messages;

/// <summary>The offers in the log that can still be answered: when each ends and what closes it.</summary>
/// <param name="log">The scrollback the offers are lines of.</param>
/// <param name="time">The clock offers expire by.</param>
internal sealed class ChatOffers(ChatLog log, TimeProvider time)
{
    // When each kind of offer was last settled: every sender's (null), or one sender's.
    private readonly Dictionary<(SystemNoticeKind Kind, string? Sender), DateTimeOffset> _settledAt = [];

    /// <summary>Gets a counter that grows when an offer closes: its buttons are rows to rebuild.</summary>
    public int Revision { get; private set; }

    /// <summary>Gets whether any offer in the log can still be answered.</summary>
    public bool HasOpen
    {
        get
        {
            for (int i = log.Count - 1; i >= 0; i--)
            {
                if (log[i].HasOpenOffer)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gives an arriving line that offers something its end, counted from its arrival.</summary>
    public void Arrive(ChatLine line)
    {
        int lifetime = line.NoticeId == 0U ? 0 : OfferLifetimes.SecondsOf(line.NoticeKind);
        if (lifetime <= 0)
        {
            return;
        }

        // Counted from arrival: nothing reads the line under a menu or the death screen.
        DateTimeOffset now = time.GetUtcNow();
        DateTimeOffset received = line.ReceivedAt ?? now;
        line.ExpiresAt = received.AddSeconds(lifetime);
        line.IsClosed = line.ExpiresAt <= now || this.WasSettled(line, received);
    }

    /// <summary>Takes an offer's buttons away: it was answered, expired or settled elsewhere.</summary>
    public void Close(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);
        line.IsClosed = true;
        this.Revision++;
    }

    /// <summary>Closes every open offer of <paramref name="kind"/>, also one that arrived but is not read yet.</summary>
    /// <param name="kind">The kind of offer.</param>
    /// <param name="sender">Who made it (the line's first argument); <see langword="null"/> closes everybody's.</param>
    public void CloseAll(SystemNoticeKind kind, string? sender = null)
    {
        _settledAt[(kind, sender)] = time.GetUtcNow();
        for (int i = 0; i < log.Count; i++)
        {
            if (log[i] is { HasOpenOffer: true } line && line.NoticeKind == kind && (sender is null || SenderOf(line) == sender))
            {
                this.Close(line);
            }
        }
    }

    /// <summary>Closes the offers whose time is up.</summary>
    public void CloseExpired()
    {
        DateTimeOffset now = time.GetUtcNow();
        for (int i = 0; i < log.Count; i++)
        {
            if (log[i] is { HasOpenOffer: true } line && line.ExpiresAt <= now)
            {
                this.Close(line);
            }
        }
    }

    private bool WasSettled(ChatLine line, DateTimeOffset received) =>
        (_settledAt.TryGetValue((line.NoticeKind, null), out DateTimeOffset all) && received <= all) ||
        (_settledAt.TryGetValue((line.NoticeKind, SenderOf(line)), out DateTimeOffset own) && received <= own);

    // An offer's first argument names who made it.
    private static string SenderOf(ChatLine line) => line.Args.Length > 0 ? line.Args[0] : string.Empty;
}

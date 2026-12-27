// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Abstractions.Chat;

/// <summary>
/// The system-line API other server features call (ADR-058): plain notices, server announcements, and offers the player
/// answers with Accept/Decline in the chat panel (trade, friend and guild invites). Notices carry a kind and arguments;
/// the client localizes them. Thread-safe.
/// </summary>
public interface ISystemNoticeService
{
    /// <summary>Sends a system line to one player.</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="kind">What the line says.</param>
    /// <param name="args">Arguments of the localized text.</param>
    void Notify(ulong connectionId, SystemNoticeKind kind, params string[] args);

    /// <summary>Sends an operator announcement to every player online.</summary>
    /// <param name="text">The announcement text (cleaned and cut to the argument limit).</param>
    void Announce(string text);

    /// <summary>
    /// Sends a system line with Accept and Decline. <paramref name="onAnswer"/> runs once, on a network thread, with the
    /// player's answer; an offer not answered within <paramref name="lifetime"/> is dropped and never calls it.
    /// </summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="kind">What the line offers.</param>
    /// <param name="lifetime">How long the offer stays answerable.</param>
    /// <param name="onAnswer">Called with <see langword="true"/> for Accept.</param>
    /// <param name="args">Arguments of the localized text.</param>
    /// <returns>The offer id, or 0 when the player is not online.</returns>
    uint Offer(ulong connectionId, SystemNoticeKind kind, TimeSpan lifetime, Action<bool> onAnswer, params string[] args);
}

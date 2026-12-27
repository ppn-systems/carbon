// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Abstractions.Chat;

/// <summary>Sends chat lines and system notices (ADR-058), one pooled packet per send shared by its recipients.</summary>
public interface IChatOutboundSink
{
    /// <summary>Sends a <c>ChatMessageEvent</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients.</param>
    /// <param name="channel">Channel.</param>
    /// <param name="senderId">Sender entity network id.</param>
    /// <param name="senderName">Sender name (the recipient's name on an outgoing whisper).</param>
    /// <param name="text">Cleaned line.</param>
    /// <param name="serverTick">World tick.</param>
    /// <param name="isOutgoing">Whether this is the sender's copy of a whisper.</param>
    void SendChatMessageEvent(
        ReadOnlySpan<ulong> recipientConnectionIds,
        ChatChannel channel,
        ulong senderId,
        string senderName,
        string text,
        ulong serverTick,
        bool isOutgoing);

    /// <summary>Sends a <c>SystemNoticeEvent</c>.</summary>
    /// <param name="recipientConnectionIds">Recipients.</param>
    /// <param name="kind">What the line says.</param>
    /// <param name="args">Arguments of the localized text.</param>
    /// <param name="noticeId">Offer id, or 0.</param>
    /// <param name="serverTick">World tick.</param>
    void SendSystemNoticeEvent(ReadOnlySpan<ulong> recipientConnectionIds, SystemNoticeKind kind, string[] args, uint noticeId, ulong serverTick);

    /// <summary>Sends a <c>ChatSettingsChangedEvent</c> (the World line's diamond fee) to a player entering the world.</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="worldFeeDiamonds">Diamonds per World line.</param>
    void SendChatSettingsChangedEvent(ulong connectionId, ushort worldFeeDiamonds);

    /// <summary>Sends the player's synced blocked-player list (<c>BlockedListChangedEvent</c>, ADR-066).</summary>
    /// <param name="connectionId">The player's connection.</param>
    /// <param name="names">Blocked character names.</param>
    void SendBlockedListChangedEvent(ulong connectionId, string[] names);
}

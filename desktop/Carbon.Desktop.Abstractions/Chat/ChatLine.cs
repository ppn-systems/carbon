// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Notices;

namespace Carbon.Desktop.Abstractions.Chat;

/// <summary>
/// One line in the chat panel (ADR-058): a player line (<see cref="Channel"/> World, Nearby, Whisper or Guild) or a
/// system line (<see cref="ChatChannel.System"/> with <see cref="NoticeKind"/> and <see cref="Args"/>, localized when
/// drawn so a language switch re-renders it).
/// </summary>
public sealed class ChatLine
{
    /// <summary>Gets the channel.</summary>
    public required ChatChannel Channel { get; init; }

    /// <summary>Gets the sender's entity network id (0 for system lines).</summary>
    public ulong SenderId { get; init; }

    /// <summary>Gets the sender's name; for an outgoing whisper, the recipient's. Empty for system lines.</summary>
    public string SenderName { get; init; } = string.Empty;

    /// <summary>Gets the cleaned text of a player line.</summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>Gets whether this is the sender's own copy of a whisper.</summary>
    public bool IsOutgoing { get; init; }

    /// <summary>Gets what a system line says.</summary>
    public SystemNoticeKind NoticeKind { get; init; }

    /// <summary>Gets the arguments of a system line.</summary>
    public string[] Args { get; init; } = [];

    /// <summary>Gets the offer id of a system line with Accept/Decline (0 when it offers no choice).</summary>
    public uint NoticeId { get; init; }

    /// <summary>Gets when the line arrived; <see langword="null"/> takes the time the panel reads it.</summary>
    public DateTimeOffset? ReceivedAt { get; init; }

    /// <summary>Gets or sets whether the offer is over: answered, expired or settled elsewhere (the buttons disappear).</summary>
    public bool IsClosed { get; set; }

    /// <summary>Gets or sets when the offer expires; <see langword="null"/> when it does not.</summary>
    public DateTimeOffset? ExpiresAt { get; set; }

    /// <summary>Gets whether the line still offers Accept/Decline.</summary>
    public bool HasOpenOffer => this.NoticeId != 0U && !this.IsClosed;

    /// <summary>Gets the slash-command feedback code when this system line came from <c>0x5018</c> (ADR-065).</summary>
    public CommandFeedbackCode CommandFeedbackCode { get; init; }

    /// <summary>Gets whether the slash-command feedback represents an error or refusal.</summary>
    public bool IsCommandError { get; init; }
}

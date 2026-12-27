// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Items.Mail;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.Mail;

/// <summary>The lines the mail logs: ids and amounts only, never a name or a message (ADR-059 D8).</summary>
internal static partial class MailLog
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Mail {Request} failed.")]
    public static partial void Failure(ILogger logger, MailRequestKind request, Exception ex);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Mail sent: character {SenderId} to {RecipientId}, letter {MailId}, stacks {Stacks}, gold {Gold}, postage {Postage}.")]
    public static partial void Sent(ILogger logger, Guid senderId, Guid recipientId, long mailId, int stacks, long gold, long postage);

    [LoggerMessage(Level = LogLevel.Information, Message = "Mail claimed: character {CharacterId}, letter {MailId}, stacks {Stacks}, gold {Gold}.")]
    public static partial void Claimed(ILogger logger, Guid characterId, long mailId, int stacks, long gold);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;

namespace Carbon.Abstractions.Mail;

/// <summary>Mail as the packet handlers see it (ADR-110). Each call answers exactly once.</summary>
public interface IMailService
{
    /// <summary>Answers with the unread count, or at a mailbox with a page of the inbox.</summary>
    ValueTask QueryAsync(ulong connectionId, bool open, int page);

    /// <summary>Sends a letter.</summary>
    ValueTask SendAsync(ulong connectionId, string recipient, string text, long gold, IReadOnlyList<MailLine> lines);

    /// <summary>Takes the gold and items of a letter.</summary>
    ValueTask ClaimAsync(ulong connectionId, long mailId);

    /// <summary>Deletes a letter.</summary>
    ValueTask DeleteAsync(ulong connectionId, long mailId);

    /// <summary>Marks a letter read.</summary>
    ValueTask MarkReadAsync(ulong connectionId, long mailId);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Items.Mail;

namespace Carbon.Abstractions.Mail;

/// <summary>Saves mail (ADR-110 D8).</summary>
public interface IMailStore
{
    /// <summary>
    /// Settles every letter that ran out of time: one with contents goes back to its sender once, with
    /// <paramref name="keepMs"/> to collect it; every other one is deleted.
    /// </summary>
    Task ExpireAsync(long nowUnixMs, long keepMs, CancellationToken ct = default);

    /// <summary>Deletes the operations made at or before <paramref name="finishedBeforeUnixMs"/> (ADR-175 D6).</summary>
    Task SweepAsync(long finishedBeforeUnixMs, CancellationToken ct = default);

    /// <summary>Finds a character by name, ignoring case, or <see langword="null"/>.</summary>
    Task<MailRecipient?> FindRecipientAsync(string name, CancellationToken ct = default);

    /// <summary>Gets a page of an inbox, newest first; expired letters are skipped.</summary>
    Task<MailInbox> ListAsync(Guid characterId, int page, int pageSize, long nowUnixMs, CancellationToken ct = default);

    /// <summary>Gets how many letters of an inbox are unopened.</summary>
    Task<int> CountUnreadAsync(Guid characterId, long nowUnixMs, CancellationToken ct = default);

    /// <summary>Gets a letter of a character's inbox that has not expired, or <see langword="null"/>.</summary>
    Task<MailRecord?> FindAsync(Guid characterId, long mailId, long nowUnixMs, CancellationToken ct = default);

    /// <summary>Marks a letter opened.</summary>
    /// <returns><see langword="false"/> when the inbox has no such letter.</returns>
    Task<bool> MarkReadAsync(Guid characterId, long mailId, CancellationToken ct = default);

    /// <summary>Deletes a letter with nothing left to collect.</summary>
    Task<MailResultCode> DeleteAsync(Guid characterId, long mailId, CancellationToken ct = default);

    /// <summary>
    /// Puts a letter from the game in the inbox (ADR-120 D3): no sender pays for it, and neither the daily send limit nor
    /// the inbox size refuses it, since what it holds exists nowhere else.
    /// </summary>
    Task DeliverAsync(MailRecord mail, long nowUnixMs, CancellationToken ct = default);

    /// <summary>Writes a new letter and its sender in one transaction: all or nothing.</summary>
    /// <returns><see cref="MailResultCode.Ok"/> when committed, else why nothing was written.</returns>
    Task<MailResultCode> SendAsync(MailSendCommit send, CancellationToken ct = default);

    /// <summary>Empties a letter and writes its claimer in one transaction: all or nothing.</summary>
    /// <returns><see cref="MailResultCode.Ok"/> when committed, else why nothing was written.</returns>
    Task<MailResultCode> ClaimAsync(MailClaimCommit claim, CancellationToken ct = default);

    /// <summary>Gets whether the operation's transaction committed.</summary>
    Task<bool> IsCommittedAsync(Guid operationId, CancellationToken ct = default);
}

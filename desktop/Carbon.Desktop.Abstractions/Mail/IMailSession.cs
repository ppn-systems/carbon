// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Mail;

/// <summary>
/// Mail (ADR-110): sends the player's intent and keeps what the server pushed. Every rule is the server's.
/// </summary>
public interface IMailSession
{
    /// <summary>Gets what the open window shows, or <see langword="null"/>.</summary>
    MailContents? Active { get; }

    /// <summary>Gets the unopened letters, as last told.</summary>
    int Unread { get; }

    /// <summary>Asks for the unread count; answered from anywhere.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryPoll();

    /// <summary>Asks to open the inbox at a mailbox.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryOpen();

    /// <summary>Stops showing mail; later pages are ignored.</summary>
    void Close();

    /// <summary>Shows another page of the inbox.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryPage(int page);

    /// <summary>Sends a letter.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TrySend(MailDraft draft);

    /// <summary>Takes a letter's items and gold.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryClaim(ulong mailId);

    /// <summary>Deletes an emptied letter.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryDelete(ulong mailId);

    /// <summary>Marks a letter opened.</summary>
    /// <returns><see langword="true"/> when sent.</returns>
    bool TryRead(ulong mailId);

    /// <summary>Gets the newest answer, refusal or arrival, once.</summary>
    /// <returns><see langword="true"/> when there was one.</returns>
    bool TryTakeReply(out MailReply reply);
}

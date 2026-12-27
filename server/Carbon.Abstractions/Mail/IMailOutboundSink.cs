// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail;

namespace Carbon.Abstractions.Mail;

/// <summary>Sends mail packets.</summary>
public interface IMailOutboundSink
{
    /// <summary>Sends a page of the recipient's inbox with the postage terms.</summary>
    void SendListMailReply(ulong connectionId, int page, MailInbox inbox, MailPostageTerms terms, long nowUnixMs);

    /// <summary>Sends the outcome of a request, or the arrival of a letter.</summary>
    void SendMailNoticeEvent(ulong connectionId, MailRequestKind request, MailResultCode result, long mailId, int unread);
}

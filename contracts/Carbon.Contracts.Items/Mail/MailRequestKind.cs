// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail.S2C;

namespace Carbon.Contracts.Items.Mail;

/// <summary>What a mail request asks for, and what a <see cref="MailNoticeEvent"/> answers (ADR-110). Values are stable on the wire.</summary>
public enum MailRequestKind : byte
{
    /// <summary>The inbox, or only the unread count.</summary>
    Query = 0,

    /// <summary>Send a letter.</summary>
    Send = 1,

    /// <summary>Take the items and gold of a letter.</summary>
    Claim = 2,

    /// <summary>Delete an emptied letter.</summary>
    Delete = 3,

    /// <summary>Mark a letter as opened.</summary>
    Read = 4,

    /// <summary>Server push only: a letter arrived.</summary>
    Arrived = 5,
}

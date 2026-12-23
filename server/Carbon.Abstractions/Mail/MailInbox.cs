// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;

namespace Carbon.Abstractions.Mail;

/// <summary>One page of an inbox.</summary>
/// <param name="Total">Letters in the inbox.</param>
/// <param name="Unread">Unopened letters.</param>
/// <param name="Mails">The page, newest first.</param>
public sealed record MailInbox(int Total, int Unread, IReadOnlyList<MailRecord> Mails);

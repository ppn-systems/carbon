// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Items.Mail;

namespace Carbon.Desktop.Abstractions.Mail;

/// <summary>The answer to a mail request, or the arrival of a letter.</summary>
/// <param name="Request">The request answered.</param>
/// <param name="Result">The outcome.</param>
public readonly record struct MailReply(MailRequestKind Request, MailResultCode Result);

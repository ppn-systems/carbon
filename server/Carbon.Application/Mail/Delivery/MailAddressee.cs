// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Mail;
using Carbon.Contracts.Items.Mail;

namespace Carbon.Application.Mail.Delivery;

/// <summary>
/// The character a letter names: why they may not be written to, or who they are and how many letters their mailbox
/// takes from this sender.
/// </summary>
internal sealed record MailAddressee(MailResultCode Refusal, MailRecipient? Recipient = null, int InboxSize = 0);

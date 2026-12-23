// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Abstractions.Mail;

/// <summary>One letter as the database holds it (ADR-110 D8).</summary>
/// <param name="MailId">Id of the letter.</param>
/// <param name="SenderId">Character it goes back to when its contents are not collected.</param>
/// <param name="SenderName">That character's name.</param>
/// <param name="RecipientId">Character whose inbox holds it.</param>
/// <param name="RecipientName">That character's name.</param>
/// <param name="Text">Message; may be empty.</param>
/// <param name="Gold">Unclaimed gold.</param>
/// <param name="Items">Unclaimed stacks, exactly as they left the sender's bag.</param>
/// <param name="ExpiresAtUnixMs">When it returns or is deleted.</param>
/// <param name="IsRead">Whether the recipient opened it.</param>
/// <param name="IsReturned">Whether it already came back once.</param>
public sealed record MailRecord(
    long MailId,
    Guid SenderId,
    string SenderName,
    Guid RecipientId,
    string RecipientName,
    string Text,
    long Gold,
    ItemSlot[] Items,
    long ExpiresAtUnixMs,
    bool IsRead = false,
    bool IsReturned = false)
{
    /// <summary>Gets whether something is left to collect.</summary>
    public bool HasContents => this.Gold > 0L || this.Items.Length > 0;
}

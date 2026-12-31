// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Economy;

[Table("mails")]
[Index(nameof(RecipientId), nameof(NegatedSentAtMs), nameof(MailId), IsOrdered = true)]
internal partial struct MailMessage
{
    [Key]
    public long MailId;

    public Guid SenderId;
    public string SenderName;
    public Guid RecipientId;
    public string RecipientName;
    public string Body;
    public long Gold;
    public byte[] Items;
    public bool HasContents;
    public long SentAtMs;
    public long NegatedSentAtMs;

    [Index(IsOrdered = true)]
    public long ExpiresAtMs;

    public bool IsRead;
    public bool Returned;
}

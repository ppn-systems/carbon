// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Economy;

[Table("mail_send_days")]
internal partial struct MailSendDay
{
    [Key]
    public Guid SenderId;

    public int Day;
    public int Sent;
}

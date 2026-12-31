// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("chat_moderation")]
internal partial struct ChatModeration
{
    [Key]
    public Guid CharacterId;

    public string BlockedNames;
    public long MutedUntilMs;
    public byte MuteLevel;
}

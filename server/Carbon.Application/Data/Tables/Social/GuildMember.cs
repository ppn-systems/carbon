// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("guild_members")]
internal partial struct GuildMember
{
    [Key]
    public Guid CharacterId;

    [Index]
    public Guid GuildId;

    public string CharacterName;
    public int Rank;
    public long JoinedAtMs;
}

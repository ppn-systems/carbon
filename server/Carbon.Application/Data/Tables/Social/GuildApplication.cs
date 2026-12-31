// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("guild_applications")]
[Index(nameof(GuildId), nameof(CharacterId), IsUnique = true)]
internal partial struct GuildApplication
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    [Index]
    public Guid GuildId;

    [Index]
    public Guid CharacterId;

    public string CharacterName;
    public long CreatedAtMs;
}

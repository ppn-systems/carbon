// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("guild_vault_log")]
[Index(nameof(GuildId), nameof(Seq), IsOrdered = true)]
internal partial struct GuildVaultLog
{
    [Key]
    [AutoIncrement]
    public ulong Id;

    [Index]
    public Guid GuildId;

    public long Seq;
    public Guid CharacterId;
    public string CharacterName;
    public int Kind;
    public ushort ItemId;
    public long Amount;
    public long AtMs;
}

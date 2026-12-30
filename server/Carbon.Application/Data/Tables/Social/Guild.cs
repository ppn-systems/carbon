// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("guilds")]
internal partial struct Guild
{
    [Key]
    public Guid GuildId;

    public string Name;

    [Index(IsUnique = true)]
    public string NameKey;

    [Index(IsUnique = true)]
    public string Tag;

    public long CreatedAtMs;
    public string Notice;
    public byte VaultLevel;
    public long DonatedGold;
    public int Renown;
    public long LastVaultLogSeq;
}

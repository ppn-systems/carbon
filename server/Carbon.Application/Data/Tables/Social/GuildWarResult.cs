// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Nalix.Database.Abstractions.Attributes;

namespace Carbon.Application.Data.Tables.Social;

[Table("guild_war_results")]
internal partial struct GuildWarResult
{
    [Key]
    public Guid WarId;

    public Guid FirstGuildId;
    public Guid SecondGuildId;

    [Index(IsOrdered = true)]
    public long EndedAtMs;

    public int FirstScore;
    public int SecondScore;
    public int FirstRenown;
    public int SecondRenown;
}

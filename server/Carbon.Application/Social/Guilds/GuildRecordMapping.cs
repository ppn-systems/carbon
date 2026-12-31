// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social.Guilds;
using Carbon.Social.Guilds;

namespace Carbon.Application.Social.Guilds;

/// <summary>A guild as the store saves it, and as it is made again from what was saved.</summary>
internal static class GuildRecordMapping
{
    /// <summary>Copies the guild and its members into the saved form.</summary>
    public static GuildRecord ToRecord(this Guild guild) =>
        new(guild.Id, guild.Name, guild.Tag, guild.CreatedUtc, [.. guild.Members], guild.Notice, guild.Renown);
}

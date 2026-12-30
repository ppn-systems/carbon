// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>
/// What the guild war asks of the guilds (ADR-097). Thread-safe; an implementation never calls into a world, so a world
/// may call it while holding its lock.
/// </summary>
public interface IGuildWarRoster
{
    /// <summary>Gets the online guild member on a connection; <see langword="false"/> when in no guild.</summary>
    bool TryGetMember(ulong connectionId, out GuildWarMember member);

    /// <summary>Gets the online member playing a character; <see langword="false"/> when offline or in no guild.</summary>
    bool TryGetMemberByCharacter(Guid characterId, out GuildWarMember member);

    /// <summary>Gets a guild that still exists.</summary>
    bool TryGetGuild(Guid guildId, out GuildWarGuild guild);

    /// <summary>Gets a guild by its tag.</summary>
    bool TryGetGuildByTag(string tag, out GuildWarGuild guild);

    /// <summary>Adds the guild's online members to <paramref name="output"/>.</summary>
    void CollectOnline(Guid guildId, List<GuildWarMember> output);

    /// <summary>Adds renown to a guild; the war saves it.</summary>
    void AddRenown(Guid guildId, int renown);
}

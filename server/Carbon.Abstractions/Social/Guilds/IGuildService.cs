// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Social.Guilds;

/// <summary>Founding a guild and what its officers do for it (ADR-060). A refusal goes back as a system notice.</summary>
public interface IGuildService
{
    /// <summary>Founds a guild led by the sender.</summary>
    ValueTask FoundAsync(ulong connectionId, string guildName, string guildTag);

    /// <summary>Invites an online player.</summary>
    ValueTask InviteAsync(ulong connectionId, string targetName);

    /// <summary>Changes the guild notice (ADR-066); empty clears it.</summary>
    ValueTask SetNoticeAsync(ulong connectionId, string notice);
}

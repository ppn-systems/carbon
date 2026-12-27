// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>What a player asks to found and run a guild (ADR-060).</summary>
public interface IGuildRequests
{
    /// <summary>Founds a guild.</summary>
    bool TryFound(string guildName, string guildTag);

    /// <summary>Invites a player.</summary>
    bool TryInvite(string targetName);

    /// <summary>Changes the guild notice (ADR-066); empty clears it.</summary>
    bool TrySetNotice(string notice);
}

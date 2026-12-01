// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Abstractions.Chat;

/// <summary>Reads the chat block lists (ADR-058) for other social features: friend requests and guild invites (ADR-060).</summary>
public interface IChatBlockList
{
    /// <summary>Gets whether the online player on <paramref name="connectionId"/> blocked <paramref name="name"/>.</summary>
    /// <param name="connectionId">The possibly blocking player's connection.</param>
    /// <param name="name">The possibly blocked character name.</param>
    /// <returns><see langword="true"/> when blocked.</returns>
    bool IsBlocking(ulong connectionId, string name);
}

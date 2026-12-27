// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Social;

/// <summary>What the player asks about friends (ADR-060). Each answers <see langword="true"/> when the request was sent.</summary>
public interface IFriendRequests
{
    /// <summary>Asks an online player to be friends.</summary>
    bool TryRequest(string targetName);

    /// <summary>Removes a friend.</summary>
    bool TryRemove(string targetName);
}

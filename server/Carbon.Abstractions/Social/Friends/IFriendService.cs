// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;

namespace Carbon.Abstractions.Social.Friends;

/// <summary>What a player asks about friends (ADR-060). A refusal goes back to the sender as a system notice.</summary>
public interface IFriendService
{
    /// <summary>Asks an online player to be friends.</summary>
    ValueTask RequestAsync(ulong connectionId, string targetName);

    /// <summary>Removes a friend from both lists.</summary>
    ValueTask RemoveAsync(ulong connectionId, string targetName);
}

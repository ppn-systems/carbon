// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Social;

/// <summary>What a <see cref="C2S.FriendCommand"/> asks for (ADR-060). Append only.</summary>
public enum FriendAction : byte
{
    /// <summary>No action.</summary>
    None = 0,

    /// <summary>Ask an online player to be friends; they answer Accept/Decline on a system line.</summary>
    Request = 1,

    /// <summary>Remove a friend (both lists).</summary>
    Remove = 2,
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Items.Forge;

/// <summary>What a player does at a forge with sockets and gems (ADR-093 D3/D4, ADR-099 D1). Never renumber a value.</summary>
public enum SocketAction : byte
{
    /// <summary>Set a gem from the bag into an empty socket.</summary>
    Insert = 0,

    /// <summary>Take the gem out of a socket, back into the bag.</summary>
    Remove = 1,

    /// <summary>Cut one rough gem into a random level 1 gem.</summary>
    Cut = 2,

    /// <summary>Combine equal gems of the bag into one of the next level.</summary>
    Combine = 3,
}

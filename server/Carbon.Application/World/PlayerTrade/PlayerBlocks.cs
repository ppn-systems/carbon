// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Abstractions.Chat;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.PlayerTrade;

/// <summary>Whether two players are kept apart by the chat block lists.</summary>
/// <param name="blocks">The block lists, or <see langword="null"/> in a world without chat. Read on every ask.</param>
internal sealed class PlayerBlocks(Func<IChatBlockList?> blocks)
{
    /// <summary>Gets whether one of the two blocks the other.</summary>
    public bool IsBetween(PlayerState one, PlayerState other) =>
        blocks() is { } list &&
        (list.IsBlocking(one.Session.ConnectionId, other.Session.CharacterName) ||
            list.IsBlocking(other.Session.ConnectionId, one.Session.CharacterName));
}

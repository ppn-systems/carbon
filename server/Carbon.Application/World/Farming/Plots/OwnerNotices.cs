// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Farming.Plots;

/// <summary>A notice to everyone who bears an owner's id. Call under the world lock.</summary>
internal sealed class OwnerNotices
{
    private readonly PlayerRegistry _players;
    private readonly WorldChatService _chat;

    public OwnerNotices(PlayerRegistry players, WorldChatService chat)
    {
        _players = players;
        _chat = chat;
    }

    public void Tell(ulong ownerId, SystemNoticeKind notice, params string[] args)
    {
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            if (StructureOwners.OwnerIdOf(pair.Value.SourceCharacter.Id) == ownerId)
            {
                _chat.QueueSystemNoticeLocked(pair.Key, notice, args);
            }
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>The actions of a chat that no session is connected to yet: all of them do nothing.</summary>
internal sealed class NoChatActions : IChatActions
{
    public void Friend(FriendAction action, string name)
    {
    }

    public void FoundGuild(string name, string tag)
    {
    }

    public void InviteToGuild(string name)
    {
    }

    public void LeaveGuild()
    {
    }

    public void Duel(string name)
    {
    }

    public void War(string tag)
    {
    }

    public void Party(PartyAction action, string name)
    {
    }

    public void Trade(ulong networkId)
    {
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Hud.Chat;

/// <summary>The actions of a chat that no session is connected to yet: all of them do nothing.</summary>
internal sealed class NoChatActions : IChatActions
{
    public void RequestFriend(string name)
    {
    }

    public void RemoveFriend(string name)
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

    public void InviteToParty(string name)
    {
    }

    public void KickFromParty(string name)
    {
    }

    public void PromoteInParty(string name)
    {
    }

    public void LeaveParty()
    {
    }

    public void DisbandParty()
    {
    }

    public void Trade(ulong networkId)
    {
    }
}

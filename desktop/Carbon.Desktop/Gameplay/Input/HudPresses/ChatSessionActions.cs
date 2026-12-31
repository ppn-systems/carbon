// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World.Economy;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Hud.Chat;
using Carbon.Desktop.Hud.Elements;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>
/// What the chat's commands and name menu reach in a world. A singleplayer world has nobody else in it, so there they do
/// nothing.
/// </summary>
internal sealed class ChatSessionActions(
    ISocialSession social,
    IPlayerTradeSession playerTrade,
    HudUiState hudState,
    DuelInteraction duels,
    GuildWarInteraction guildWars,
    PartyInteraction party) : IChatActions
{
    private bool IsAlone => hudState.IsAlone;

    public void RequestFriend(string name)
    {
        if (!this.IsAlone)
        {
            _ = social.FriendRequests.TryRequest(name);
        }
    }

    public void RemoveFriend(string name)
    {
        if (!this.IsAlone)
        {
            _ = social.FriendRequests.TryRemove(name);
        }
    }

    public void FoundGuild(string name, string tag)
    {
        if (!this.IsAlone)
        {
            _ = social.GuildRequests.TryFound(name, tag);
        }
    }

    public void InviteToGuild(string name)
    {
        if (!this.IsAlone)
        {
            _ = social.GuildRequests.TryInvite(name);
        }
    }

    public void LeaveGuild()
    {
        if (!this.IsAlone)
        {
            _ = social.MembershipRequests.TryLeave();
        }
    }

    public void Duel(string name)
    {
        if (!this.IsAlone)
        {
            duels?.InviteByName(name);
        }
    }

    public void War(string tag)
    {
        if (!this.IsAlone)
        {
            guildWars?.Challenge(tag);
        }
    }

    public void InviteToParty(string name)
    {
        if (!this.IsAlone)
        {
            party?.Invite(name);
        }
    }

    public void KickFromParty(string name)
    {
        if (!this.IsAlone)
        {
            party?.Kick(name);
        }
    }

    public void PromoteInParty(string name)
    {
        if (!this.IsAlone)
        {
            party?.Promote(name);
        }
    }

    public void LeaveParty()
    {
        if (!this.IsAlone)
        {
            party?.Leave();
        }
    }

    public void DisbandParty()
    {
        if (!this.IsAlone)
        {
            party?.Disband();
        }
    }

    public void Trade(ulong networkId)
    {
        if (!this.IsAlone)
        {
            _ = playerTrade.TryRequest(networkId);
        }
    }
}

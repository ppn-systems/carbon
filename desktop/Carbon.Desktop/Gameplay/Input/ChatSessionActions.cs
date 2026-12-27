// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Parties;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Duels;
using Carbon.Desktop.Gameplay.GuildWars;
using Carbon.Desktop.Gameplay.Parties;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Chat;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>
/// What the chat's commands and name menu reach in a world. A singleplayer world has nobody else in it, so there they do
/// nothing.
/// </summary>
internal sealed class ChatSessionActions(
    IWorldSession session,
    HudUiState hudState,
    DuelInteraction duels,
    GuildWarInteraction guildWars,
    PartyInteraction party) : IChatActions
{
    private bool IsAlone => hudState.IsSingleplayer;

    public void Friend(FriendAction action, string name)
    {
        if (!this.IsAlone)
        {
            _ = session.Social.TryFriend(action, name);
        }
    }

    public void FoundGuild(string name, string tag)
    {
        if (!this.IsAlone)
        {
            _ = session.Social.TryGuild(GuildAction.Create, string.Empty, name, tag);
        }
    }

    public void InviteToGuild(string name)
    {
        if (!this.IsAlone)
        {
            _ = session.Social.TryGuild(GuildAction.Invite, name);
        }
    }

    public void LeaveGuild()
    {
        if (!this.IsAlone)
        {
            _ = session.Social.TryGuild(GuildAction.Leave, string.Empty);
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

    public void Party(PartyAction action, string name)
    {
        if (!this.IsAlone)
        {
            party?.Send(action, name);
        }
    }

    public void Trade(ulong networkId)
    {
        if (!this.IsAlone)
        {
            _ = session.PlayerTrade.TryRequest(networkId);
        }
    }
}

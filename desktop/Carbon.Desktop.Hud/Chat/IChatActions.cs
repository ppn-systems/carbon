// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Parties;

namespace Carbon.Desktop.Hud.Chat;

/// <summary>What the chat asks of friends, the guild, duels, wars, the party and trading.</summary>
internal interface IChatActions
{
    /// <summary>Asks for or ends a friendship.</summary>
    void Friend(FriendAction action, string name);

    /// <summary>Founds a guild.</summary>
    void FoundGuild(string name, string tag);

    /// <summary>Invites a player to the guild.</summary>
    void InviteToGuild(string name);

    /// <summary>Leaves the guild.</summary>
    void LeaveGuild();

    /// <summary>Challenges a player to a duel.</summary>
    void Duel(string name);

    /// <summary>Challenges the guild with the tag to a war.</summary>
    void War(string tag);

    /// <summary>Sends a party request; the name is empty for those about the whole party.</summary>
    void Party(PartyAction action, string name);

    /// <summary>Asks the player with this entity id to trade.</summary>
    void Trade(ulong networkId);
}

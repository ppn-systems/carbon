// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Hud.Chat;

/// <summary>What the chat asks of friends, the guild, duels, wars, the party and trading.</summary>
internal interface IChatActions
{
    /// <summary>Asks for a friendship.</summary>
    void RequestFriend(string name);

    /// <summary>Ends a friendship.</summary>
    void RemoveFriend(string name);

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

    /// <summary>Invites a player to the party.</summary>
    void InviteToParty(string name);

    /// <summary>Removes a member from the party.</summary>
    void KickFromParty(string name);

    /// <summary>Hands the party's lead to a member.</summary>
    void PromoteInParty(string name);

    /// <summary>Leaves the party.</summary>
    void LeaveParty();

    /// <summary>Ends the party.</summary>
    void DisbandParty();

    /// <summary>Asks the player with this entity id to trade.</summary>
    void Trade(ulong networkId);
}

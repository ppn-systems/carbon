// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence.Identity;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.WorldChat;
using Carbon.Contracts.Social.Notices;
using Carbon.Maps.Building.Structures;

namespace Carbon.Application.World.Needs;

/// <summary>Makes the bed a player lies down in their home (ADR-139). Call under the world lock.</summary>
internal sealed class HomeClaim(HomeBedRule rule, ICharacterChanges characters, WorldChatService notices, string worldId)
{
    /// <summary>
    /// Makes the bed on the tile the home of <paramref name="state"/> when it may be one, and tells the player when that
    /// changed their home.
    /// </summary>
    public void ClaimLocked(PlayerState state, int tileX, int tileY)
    {
        if (!rule.TryResolve(StructureOwners.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY, out int anchorX, out int anchorY))
        {
            return;
        }

        CharacterHome home = new(worldId, anchorX, anchorY);
        if (state.Home == home)
        {
            return;
        }

        state.Home = home;
        characters.MarkDirty(state, inventoryChanged: false);
        notices.QueueSystemNoticeLocked(state.Session.ConnectionId, SystemNoticeKind.HomeSet, []);
    }
}

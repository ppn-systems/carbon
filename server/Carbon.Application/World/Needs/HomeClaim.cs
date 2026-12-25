// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Construction;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Needs;

/// <summary>Makes the bed a player lies down in their home (ADR-139). Call under the world lock.</summary>
internal sealed class HomeClaim(HomeBedRule rule, ICharacterChanges characters, string worldId)
{
    /// <summary>
    /// Makes the bed on the tile the home of <paramref name="state"/> when it may be one. Answers whether the home
    /// changed.
    /// </summary>
    public bool ClaimLocked(PlayerState state, int tileX, int tileY)
    {
        if (!rule.TryResolve(ConstructionService.OwnerIdOf(state.SourceCharacter.Id), tileX, tileY, out int anchorX, out int anchorY))
        {
            return false;
        }

        CharacterHome home = new(worldId, anchorX, anchorY);
        if (state.Home == home)
        {
            return false;
        }

        state.Home = home;
        characters.MarkDirty(state, inventoryChanged: false);
        return true;
    }
}

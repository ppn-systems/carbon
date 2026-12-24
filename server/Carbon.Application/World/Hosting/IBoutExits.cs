// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Takes a player out of a duel or a war before something else changes them. Call under the world lock.</summary>
internal interface IBoutExits
{
    /// <summary>Calls off the player's duel, restoring both fighters, or sends a war fighter home.</summary>
    void LeaveBout(PlayerState state);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a war does with a player who enters or leaves. Call under the world lock.</summary>
internal interface IWarRoster
{
    /// <summary>Makes the player a fighter of the war they belong to.</summary>
    void AttachWarFighterLocked(PlayerState state);

    /// <summary>Takes a leaving player out of the war.</summary>
    void RemoveWarFighterLocked(PlayerState state);
}

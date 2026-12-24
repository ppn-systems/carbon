// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Gives a player power and potential for something they did, with what a new stage brings.</summary>
internal interface IPowerAwards
{
    /// <summary>Adds <paramref name="amount"/> to the player's power and potential. Call under the world lock.</summary>
    void AwardPower(PlayerState state, ulong amount);
}

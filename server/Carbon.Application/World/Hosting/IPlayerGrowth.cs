// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>Raises a player's power and stages what follows from it. Call under the world lock.</summary>
internal interface IPlayerGrowth
{
    void GrantPowerAndPotential(PlayerState state, ulong amount);

    /// <summary>Stages the player's own stats, with the level-up line when <paramref name="leveledUp"/>.</summary>
    void SyncStats(PlayerState state, bool leveledUp);

    /// <summary>Has the level change announced once the tick is over.</summary>
    void StageLevelChange(PlayerState state);
}

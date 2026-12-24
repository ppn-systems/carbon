// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Players;

namespace Carbon.Application.World.Hosting;

/// <summary>What a death means in the tower and in a rift. Call under the world lock.</summary>
internal interface IArenaFallen
{
    void DieInTower(PlayerState victim);

    void DieInRift(PlayerState victim);
}

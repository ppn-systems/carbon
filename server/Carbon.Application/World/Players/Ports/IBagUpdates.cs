// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a player is told of their own bag. Call under the world lock.</summary>
internal interface IBagUpdates
{
    /// <summary>Stages the slots that differ from before.</summary>
    int Stage(PlayerState player, ReadOnlySpan<ItemSlot> before);

    /// <summary>Stages the player's wallet.</summary>
    void StageWallet(PlayerState player);
}

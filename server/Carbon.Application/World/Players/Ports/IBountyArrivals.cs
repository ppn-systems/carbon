// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;

namespace Carbon.Application.World.Players.Ports;

/// <summary>What the bounty board hears of players coming and going.</summary>
internal interface IBountyArrivals
{
    /// <summary>Tells the board a character has entered.</summary>
    void Entered(Guid characterId);

    /// <summary>Tells the board a character has left. Call under the world lock.</summary>
    void LeftLocked(Guid characterId);
}

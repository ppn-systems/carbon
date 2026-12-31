// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What keeps a player's record in this world. Call under the world lock.</summary>
internal interface IRecordHolds
{
    /// <summary>Gets whether the record stays here whatever the journey.</summary>
    bool IsRecordHeld(PlayerState state);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>What a player's movement costs their needs. Call under the world lock.</summary>
internal interface IActivityReport
{
    /// <summary>Reports what the player did this tick.</summary>
    void ReportLocked(PlayerState state, bool isSprinting);
}

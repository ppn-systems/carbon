// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The training a player's skills get on a tick. Call under the world lock.</summary>
internal interface ISkillPulse
{
    /// <summary>Steps the player's training.</summary>
    void StepLocked(PlayerState state);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Application.World.Players.Ports;

/// <summary>The training a restored player catches up on. Call under the world lock.</summary>
internal interface ISkillCatchUp
{
    /// <summary>Applies the training due by now.</summary>
    bool TickSkillTraining(PlayerState state, long utcNowMs);
}

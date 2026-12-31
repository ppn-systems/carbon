// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;

namespace Carbon.Application.World.Progression;

/// <summary>Once a second, moves a training skill on by the time that passed. Call under the world lock.</summary>
internal sealed class SkillTrainingPulse(SkillTrainingService training, TimeProvider time, IWorldClock clock, ushort tickRate) : ISkillPulse
{
    /// <summary>Advances one player's training.</summary>
    public void StepLocked(PlayerState state)
    {
        if ((clock.CurrentTick % tickRate) == 0UL && state.Progression.IsTrainingSkill)
        {
            _ = training.TickSkillTraining(state, time.GetUtcNow().ToUnixTimeMilliseconds());
        }
    }
}

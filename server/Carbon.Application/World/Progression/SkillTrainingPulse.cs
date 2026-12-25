// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;

namespace Carbon.Application.World.Progression;

/// <summary>Once a second, moves a training skill on by the time that passed. Call under the world lock.</summary>
internal sealed class SkillTrainingPulse(CharacterProgressionService progression, TimeProvider time, IWorldClock clock, ushort tickRate)
{
    /// <summary>Advances one player's training.</summary>
    public void StepLocked(PlayerState state)
    {
        if ((clock.CurrentTick % tickRate) == 0UL && state.Progression.IsTrainingSkill)
        {
            _ = progression.TickSkillTraining(state, time.GetUtcNow().ToUnixTimeMilliseconds());
        }
    }
}

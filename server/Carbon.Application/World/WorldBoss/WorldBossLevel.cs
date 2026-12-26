// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;
using Carbon.Economy.WorldBoss;

namespace Carbon.Application.World.WorldBoss;

/// <summary>How strong the boss is raised: as far as the players present are (ADR-102). Call under the world lock.</summary>
internal sealed class WorldBossLevel(PlayerRegistry players, CharacterProgressionService progression)
{
    public int ForPlayersLocked(WorldBossDocument settings)
    {
        Span<int> stages = stackalloc int[Math.Min(players.Count, 512)];
        int count = 0;
        foreach (KeyValuePair<ulong, PlayerState> pair in players)
        {
            if (count < stages.Length)
            {
                stages[count++] = progression.Config.StagePower.GetEquivalentStage(pair.Value.Power);
            }
        }

        return WorldBossRules.Level(stages[..count], settings.MinLevel, settings.MaxLevel);
    }
}

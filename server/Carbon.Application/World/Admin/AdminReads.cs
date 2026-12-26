// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Progression;

namespace Carbon.Application.World.Admin;

/// <summary>What a command reads of the world before it asks for anything.</summary>
internal sealed class AdminReads(
    Lock gate,
    string worldId,
    PlayerRegistry players,
    CharacterProgressionService progression,
    WorldEnvironmentState environment,
    IWorldClock clock)
{
    /// <summary>The world's environment as of the current tick.</summary>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot()
    {
        lock (gate)
        {
            return environment.Snapshot(clock.CurrentTick);
        }
    }

    /// <summary>The world and level of a connected player.</summary>
    public bool TryGetPlayerContext(ulong connectionId, out string hostedWorldId, out int playerLevel)
    {
        hostedWorldId = worldId;
        if (connectionId == 0UL)
        {
            playerLevel = 1;
            return false;
        }

        lock (gate)
        {
            if (players.TryGetByConnection(connectionId, out PlayerState? player))
            {
                playerLevel = (ushort)progression.Config.StagePower.GetEquivalentStage(player.Power);
                return true;
            }
        }

        playerLevel = 1;
        return false;
    }
}

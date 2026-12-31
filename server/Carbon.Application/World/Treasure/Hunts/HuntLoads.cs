// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Application.World.Players.Ports;
using Carbon.Contracts.Adventures.Treasure;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Treasure.Hunts;

/// <summary>Reads the hunt of a character who enters, outside the world lock.</summary>
internal sealed class HuntLoads(
    Lock gate,
    PlayerRegistry players,
    TreasureHuntLedger ledger,
    RunningHunts hunts,
    TreasureStatuses statuses,
    HuntingGround ground,
    ILogger logger) : IHuntHydration
{
    /// <summary>Loads the entering character's hunt. Call outside the world lock.</summary>
    public void StartLoad(ulong connectionId, PlayerState state)
    {
        if (!ground.HostsHunts || state is null)
        {
            return;
        }

        Guid id = state.SourceCharacter.Id;
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (gate)
        {
            hunts.LoadingLocked(id, done.Task);
        }

        _ = this.LoadAsync(connectionId, id, done);
    }

    private async Task LoadAsync(ulong connectionId, Guid id, TaskCompletionSource done)
    {
        try
        {
            TreasureHuntRecord? record = await ledger.LoadAsync(id).ConfigureAwait(false);
            lock (gate)
            {
                if (record is not null && record.WorldId == ground.WorldId &&
                    players.TryGetByConnection(connectionId, out PlayerState? state) && state.SourceCharacter.Id == id)
                {
                    TreasureHunt hunt = hunts.RestoreLocked(record);

                    // A client that does not know its world yet is shown it when it does.
                    if (state.KnowsWorld)
                    {
                        statuses.QueueLocked(connectionId, TreasureEvent.Circle, hunt);
                    }
                }

                hunts.LoadedLocked(id, done.Task);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // The load stays marked, so no map can be used over a hunt that was not read.
            logger.LogWarning(ex, "Loading the treasure hunt of character {CharacterId} failed.", id);
        }
        finally
        {
            done.SetResult();
        }
    }
}

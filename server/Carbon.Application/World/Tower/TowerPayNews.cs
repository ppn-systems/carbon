// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Persistence.Progression;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Common;

namespace Carbon.Application.World.Tower;

/// <summary>Finds the climber a floor's pay is for, and tells them of it. Called only under the world lock.</summary>
internal sealed class TowerPayNews(PlayerRegistry players, OutboundTickBuffer outbound)
{
    public static TowerStackWire[] Wire(IReadOnlyList<TowerHolding>? items)
    {
        TowerStackWire[] wired = new TowerStackWire[items?.Count ?? 0];
        for (int i = 0; i < wired.Length; i++)
        {
            wired[i] = new TowerStackWire { ItemId = (ushort)items![i].ItemId, Count = (ushort)Math.Min(items[i].Count, ushort.MaxValue) };
        }

        return wired;
    }

    public bool TryFindClimber(Guid characterId, out ulong connectionId, out PlayerState state)
    {
        foreach (KeyValuePair<ulong, PlayerState> climber in players)
        {
            if (climber.Value.SourceCharacter.Id == characterId)
            {
                (connectionId, state) = (climber.Key, climber.Value);
                return true;
            }
        }

        (connectionId, state) = (0UL, null!);
        return false;
    }

    /// <summary>Tells the climber, when they are still here, what a floor paid and whether some of it waits.</summary>
    public void TellLocked(Guid characterId, TowerPaidFloor floor, bool held)
    {
        if (this.TryFindClimber(characterId, out ulong connectionId, out _))
        {
            outbound.Pending.TowerStatuses.Add((connectionId, Notice(floor.Floor, floor.Pay, held)));
        }
    }

    private static TowerStatusSnapshot Notice(int floor, TowerProgressRecord rolled, bool held) =>
        new(
            OpStatus.Ok,
            TowerError.None,
            IsReply: false,
            TowerPhase.None,
            TowerEndReason.None,
            0,
            0,
            0,
            PaidFloor: (ushort)floor,
            Gold: (int)Math.Min(rolled.WaitingGold, int.MaxValue),
            IsHeld: held,
            Items: Wire(rolled.WaitingItems));
}

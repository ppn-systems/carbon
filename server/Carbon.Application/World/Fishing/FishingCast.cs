// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Activities;
using Carbon.Contracts.Common;
using Carbon.Economy.Fishing;
using Carbon.Items.Containers;

namespace Carbon.Application.World.Fishing;

/// <summary>Fishing (ADR-083): a player casts. The server rolls the wait with the secret key.</summary>
internal sealed class FishingCast(Lock gate, PlayerRegistry players, WorldTables tables, FishingLines lines, CastTarget targets, BiteWait waits)
{
    /// <summary>
    /// Casts the held rod at a water tile. Synchronous form used by the tick and tests; handlers queue it for the tick. A
    /// refused cast changes nothing, and a running cast is never replaced.
    /// </summary>
    public OpStatus TryFishingCast(ulong connectionId, int tileX, int tileY)
    {
        lock (gate)
        {
            FishingTable? table = tables.Fishing;
            if (table is null ||
                !players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !lines.TryGetFisherLocked(state, out Vector2 position))
            {
                return OpStatus.Forbidden;
            }

            if (state.Fishing.IsActive)
            {
                return OpStatus.Conflict;
            }

            byte slot = state.Session.SelectedHotbarSlot;
            ItemSlot held = state.Inventory.GetSlot(slot);
            if (held.IsEmpty || !table.TryGetRod(held.ItemId, out FishingRod rod))
            {
                return OpStatus.Forbidden;
            }

            OpStatus target = targets.JudgeLocked(table, position, tileX, tileY);
            if (target != OpStatus.Ok)
            {
                return target;
            }

            uint baitId = BaitSupply.First(table, state);
            _ = table.TryGetBait(baitId, out FishingBait bait);
            FishingLine line = new()
            {
                TileX = tileX,
                TileY = tileY,
                RodItemId = held.ItemId,
                Slot = slot,
                BaitId = baitId,
                Biome = targets.BiomeUnder(position),
            };
            lines.StartLocked(state, line, waits.RollLocked(in rod, in bait, state.Session.PlayerNetworkId, position));
            return OpStatus.Ok;
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common;
using Carbon.Economy.Settlements;
using Carbon.Maps.Settlements;
using Carbon.Simulation.ECS;

namespace Carbon.Application.World.Seasons;

/// <summary>
/// The festival keeper of the one world that has one (ADR-109): stands there while an event runs, and trades with whoever
/// is beside them. Call under the world lock.
/// </summary>
internal sealed class FestivalKeeper(WorldTables tables, VillagerStaffing staffing, NpcReach people)
{
    /// <summary>Gets the network id of the keeper standing in this world, or 0.</summary>
    public ulong NetworkId { get; private set; }

    /// <summary>Brings the keeper in while <paramref name="season"/> runs, and sends them away when nothing does.</summary>
    public void KeepLocked(SeasonKind season)
    {
        if (season != SeasonKind.None)
        {
            if (this.NetworkId == 0UL && tables.Economy?.Festivals is { } festivals)
            {
                SettlementOrigin square = new(festivals.KeeperTileX, festivals.KeeperTileY, (byte)VillageStyle.Temperate);
                this.NetworkId = staffing.TryFill(SettlementCast.FestivalKeeper, in square);
            }
        }
        else if (this.NetworkId != 0UL)
        {
            staffing.Dismiss(this.NetworkId);
            this.NetworkId = 0UL;
        }
    }

    /// <summary>Whether <paramref name="keeperNetworkId"/> is this keeper and the player stands beside them.</summary>
    public bool IsBeside(ulong keeperNetworkId, Entity player) =>
        keeperNetworkId == this.NetworkId && keeperNetworkId != 0UL &&
        people.TryGetBody(keeperNetworkId, out Entity keeper) && people.IsBeside(player, keeper);
}

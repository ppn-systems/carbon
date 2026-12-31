// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Application.World.Core;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Ports;
using Carbon.Application.World.Replication;
using Carbon.Application.World.Replication.Messages.Inventory;
using Carbon.Contracts.Common;
using Carbon.Items.Crafting;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Data;

namespace Carbon.Application.World.Smelting;

/// <summary>
/// Who watches which furnace and what they are sent (ADR-053 D7): the state when the window opens, after a transfer and
/// when a smelt starts, completes or stops. Call under the world lock; the pushes allocate nothing.
/// </summary>
internal sealed class FurnaceWatchers(
    FurnaceReach reach,
    FurnaceTiles tiles,
    PlayerRegistry players,
    BurningFurnaces burning,
    WorldTables tables,
    OutboundTickBuffer outbound,
    ushort tickRate) : IContainerViews
{
    private readonly FurnaceReach _reach = reach ?? throw new ArgumentNullException(nameof(reach));
    private readonly FurnaceTiles _tiles = tiles ?? throw new ArgumentNullException(nameof(tiles));
    private readonly PlayerRegistry _players = players ?? throw new ArgumentNullException(nameof(players));
    private readonly BurningFurnaces _burning = burning ?? throw new ArgumentNullException(nameof(burning));
    private readonly WorldTables _tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly OutboundTickBuffer _outbound = outbound ?? throw new ArgumentNullException(nameof(outbound));
    private readonly ushort _tickRate = tickRate;
    private readonly Dictionary<ulong, long> _viewers = new(16);

    /// <summary>Opens or closes a furnace window (synchronous form for the tick and tests).</summary>
    /// <param name="connectionId">Requesting player connection.</param>
    /// <param name="tileX">World tile X of the furnace.</param>
    /// <param name="tileY">World tile Y of the furnace.</param>
    /// <param name="open">Whether to open or close.</param>
    /// <returns>The outcome.</returns>
    public OpStatus Open(ulong connectionId, int tileX, int tileY, bool open)
    {
        if (!open)
        {
            this.Remove(connectionId);
            return OpStatus.Ok;
        }

        OpStatus status = _reach.Resolve(connectionId, tileX, tileY, out _, out _, out FurnaceState furnace);
        if (status != OpStatus.Ok)
        {
            return status;
        }

        this.Watch(connectionId, tileX, tileY);
        this.Queue(connectionId, OpStatus.Ok, tileX, tileY, in furnace);
        return OpStatus.Ok;
    }

    /// <summary>Sends a player what happens to the furnace on the tile from now on.</summary>
    public void Watch(ulong connectionId, int tileX, int tileY) => _viewers[connectionId] = TileKey.Pack(tileX, tileY);

    /// <summary>Stops sending furnace updates to a player: a closed window or a player leaving the world.</summary>
    public void Remove(ulong connectionId) => _ = _viewers.Remove(connectionId);

    /// <summary>Tells those watching the furnace on the tile how it is now.</summary>
    public void Tell(int tileX, int tileY, in FurnaceState furnace)
    {
        if (_viewers.Count == 0)
        {
            return;
        }

        long key = TileKey.Pack(tileX, tileY);
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            if (viewer.Value != key)
            {
                continue;
            }

            // A right taken back while the window is open ends the pushes, as it ends the transfers.
            if (_players.TryGetByConnection(viewer.Key, out PlayerState? state) && _reach.MayUse(state, tileX, tileY))
            {
                this.Queue(viewer.Key, OpStatus.Ok, tileX, tileY, in furnace);
            }
            else
            {
                _ = _viewers.Remove(viewer.Key);
            }
        }
    }

    /// <summary>Tells those watching a furnace that no longer stands that it is gone, and closes their windows.</summary>
    public void DismissGone()
    {
        // An open furnace need not hold anything, so the viewers are asked on their own. Removing the current entry does not
        // disturb the walk.
        foreach (KeyValuePair<ulong, long> viewer in _viewers)
        {
            (int tileX, int tileY) = TileKey.Unpack(viewer.Value);
            if (_tiles.Stands(tileX, tileY))
            {
                continue;
            }

            _ = _viewers.Remove(viewer.Key);
            this.Queue(viewer.Key, OpStatus.NotFound, tileX, tileY, default);
        }
    }

    private void Queue(ulong connectionId, OpStatus status, int tileX, int tileY, in FurnaceState furnace)
    {
        SmeltingTable table = _tables.ItemRules.RecipeCatalog.Smelting;
        float smeltSeconds = table.TryGetByInput(furnace.InputItemId, out SmeltingRecipe recipe) ? recipe.SmeltSeconds : 0f;
        bool lit = _burning.Burns(TileKey.Pack(tileX, tileY)) && furnace.IsSmelting;
        FurnaceStatusSnapshot snapshot = new(status, tileX, tileY, furnace, (float)furnace.ProgressTicks / _tickRate, smeltSeconds, lit);
        _outbound.Pending.FurnaceStatuses.Add(new OutboundFurnaceStatus(connectionId, snapshot));
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Core;
using Carbon.Application.World.Inventory.Forge;
using Carbon.Application.World.Inventory.Slots;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Contracts.Common;
using Carbon.Items.Containers;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;

namespace Carbon.Host.Tests;

/// <summary>One slot command of a test: the kind of the queue and its arguments.</summary>
internal readonly record struct SlotAsk(WorldCommandKind Kind, ushort SlotA, ushort SlotB = 0, int Quantity = 0, ushort ExpectedItemId = 0);

/// <summary>
/// The rules of the works on a bag without a world: each is called on a player the test made. No frame runs around them, so
/// they have no runner and tell nobody.
/// </summary>
internal sealed class BagRig
{
    private const float TileSize = 32f;

    private readonly SlotArrangement _slots;

    public BagRig(
        ChunkWorld2D world, WorldTables tables, IWorldClock clock, GroundLootService groundLoot,
        Func<Vector2, float, NpcCapabilities, bool>? hasNearbyNpc = null)
    {
        this.Venues = new CraftingVenueQuery(world, TileSize, hasNearbyNpc ?? ((_, _, _) => false));
        this.Craft = new BagCraft(this.Venues, tables, clock);
        this.Drop = new ItemDrop(null!, tables, clock, groundLoot, tickRate: 30, isArena: false);
        this.Repair = new RepairWork(null!, this.Venues, tables, clock);
        this.Enhance = new EnhanceWork(null!, this.Venues, tables, clock, TestGameplayEntropy.Create(42UL), null!);
        _slots = new SlotArrangement(null!, tables);
    }

    public CraftingVenueQuery Venues { get; }

    public BagCraft Craft { get; }

    public ItemDrop Drop { get; }

    public RepairWork Repair { get; }

    public EnhanceWork Enhance { get; }

    /// <summary>Runs a slot command's rule, as its handler does under the frame.</summary>
    public OpStatus Execute(PlayerState state, in SlotAsk ask, Vector2 position, List<(ushort SlotIndex, ItemSlot Slot)> changed)
    {
        changed.Clear();
        WorldCommand command = new(ask.Kind, state.Session.ConnectionId, 0, 0, default, default, ask.SlotA, ask.SlotB, ask.Quantity, ask.ExpectedItemId);
        return ask.Kind == WorldCommandKind.DropInventoryItem
            ? this.Drop.ArrangeLocked(state, position, in command, changed)
            : _slots.ArrangeLocked(state, position, in command, changed);
    }
}

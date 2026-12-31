// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Catalogs;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Player.Inventory;
using Carbon.Maps.Building.Structures;

namespace Carbon.Desktop.Networking.World.Building;

/// <summary>
/// What the client judges before it asks to build: the definition, the tool in hand, a frame taken up by hand and the
/// world boss's ground. It only saves a request; it says nothing and the server judges.
/// </summary>
/// <param name="world">The replicated world.</param>
/// <param name="structures">The structures' definitions in use.</param>
/// <param name="items">The item rules in use.</param>
/// <param name="bag">The tool in hand.</param>
/// <param name="local">Whether the hero builds in creative mode.</param>
/// <param name="construction">The frames that stand.</param>
/// <param name="worldBoss">Where the world boss is.</param>
internal sealed class PlacementChecks(
    ReplicatedWorld world,
    SyncedStructureCatalog structures,
    SyncedItemCatalog items,
    InventoryBag bag,
    HeroGrowth local,
    ConstructionSession construction,
    Func<WorldBossView> worldBoss)
{
    private readonly ReplicatedWorld _world = world ?? throw new ArgumentNullException(nameof(world));
    private readonly SyncedStructureCatalog _structures = structures ?? throw new ArgumentNullException(nameof(structures));
    private readonly SyncedItemCatalog _items = items ?? throw new ArgumentNullException(nameof(items));
    private readonly InventoryBag _bag = bag ?? throw new ArgumentNullException(nameof(bag));
    private readonly HeroGrowth _local = local ?? throw new ArgumentNullException(nameof(local));
    private readonly ConstructionSession _construction = construction ?? throw new ArgumentNullException(nameof(construction));
    private readonly Func<WorldBossView> _worldBoss = worldBoss ?? throw new ArgumentNullException(nameof(worldBoss));

    public bool TryDefine(StructureKind type, out StructureDefinition definition)
    {
        definition = null!;
        return _structures.Current is { } catalog && catalog.TryGet(type, out definition);
    }

    /// <summary>Gets whether the hero may place the piece with what they hold.</summary>
    public bool HasTool(StructureDefinition piece)
    {
        lock (_world.Gate)
        {
            return _items.Rules.CanPlaceStructure(
                _bag.Container.Slots, _bag.SelectedSlot, piece.Type, piece.ToolTier, _local.IsCreative);
        }
    }

    /// <summary>
    /// Gets whether one of the tiles lies in an open frame of a piece built from its own kit, which is taken up without a
    /// tool; whose it may be, the server judges.
    /// </summary>
    public bool TakesUpByHand(ReadOnlySpan<(int X, int Y)> tiles, StructureDefinition piece)
    {
        lock (_world.Gate)
        {
            if (!_items.Rules.IsBuiltFromItsKit(piece.Type, piece.Cost))
            {
                return false;
            }

            foreach ((int x, int y) in tiles)
            {
                if (_construction.HasOpenFrameLocked(x, y, piece.Type))
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Gets how many of the tiles lie where the world boss lets nothing be built (ADR-102 D7).</summary>
    public int CountOnBossGround(ReadOnlySpan<(int X, int Y)> tiles)
    {
        WorldBossView boss = _worldBoss();
        if (!boss.IsOnMap || _world.ChunkWorld is not { } world)
        {
            return 0;
        }

        int inside = 0;
        foreach ((int x, int y) in tiles)
        {
            inside += boss.ForbidsBuilding(x, y, world.TileSize) ? 1 : 0;
        }

        return inside;
    }
}

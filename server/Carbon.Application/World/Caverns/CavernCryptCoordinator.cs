// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Entities;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Storage;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Coordinates subterranean crypt chest boss-lock checks via spatial overlap queries and seeds
/// <c>CryptChest</c> containers using <see cref="CavernChestLootRoller"/> (ADR-077).
/// </summary>
internal sealed class CavernCryptCoordinator
{
    private const float CryptBossLockRadiusTiles = 22f;

    private readonly Func<int, int, uint> _rollTreasureMap;
    private readonly WorldSimulation _simulation;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly ChestService _chests;
    private readonly IGameplayEntropy _entropy;
    private readonly Func<ItemCatalog> _itemCatalog;
    private readonly Func<ulong> _currentTick;
    private readonly float _tileSize;
    private readonly uint _monsterLayer;
    private readonly Entity[] _overlapScratch = new Entity[32];

    private ItemCatalog? _cachedCatalog;
    private CavernChestLootRoller.CavernChestLootTable? _cachedTable;

    /// <summary>Initializes a new instance of the <see cref="CavernCryptCoordinator"/> class.</summary>
    public CavernCryptCoordinator(
        Func<int, int, uint> rollTreasureMap,
        WorldSimulation simulation,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        ChestService chests,
        IGameplayEntropy entropy,
        Func<ItemCatalog> itemCatalog,
        Func<ulong> currentTick,
        float tileSize,
        uint monsterLayer)
    {
        _rollTreasureMap = rollTreasureMap ?? throw new ArgumentNullException(nameof(rollTreasureMap));
        _simulation = simulation ?? throw new ArgumentNullException(nameof(simulation));
        _actorsByNetworkId = actorsByNetworkId ?? throw new ArgumentNullException(nameof(actorsByNetworkId));
        _chests = chests ?? throw new ArgumentNullException(nameof(chests));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _itemCatalog = itemCatalog ?? throw new ArgumentNullException(nameof(itemCatalog));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
        _tileSize = tileSize;
        _monsterLayer = monsterLayer;
    }

    /// <summary>
    /// Returns <see langword="true"/> if an alive boss monster is within <c>22</c> tiles of
    /// (<paramref name="tileX"/>, <paramref name="tileY"/>), locking nearby <c>CryptChest</c>s.
    /// </summary>
    public bool IsCryptChestBossLocked(int tileX, int tileY)
    {
        Vector2 center = new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);
        float radius = CryptBossLockRadiusTiles * _tileSize;
        _simulation.OverlapCircle(center, radius, _overlapScratch, out int count, _monsterLayer);

        for (int i = 0; i < count; i++)
        {
            Entity entity = _overlapScratch[i];
            if (!_simulation.Entities.IsAlive(entity) ||
                !_simulation.TryGetNetworkIdentity(entity, out NetworkIdentity netId) ||
                !_actorsByNetworkId.TryGetValue(netId.NetworkId, out NpcActorProfile actor))
            {
                continue;
            }

            if (actor.Rank == MonsterRank.Boss)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Seeds an empty <c>CryptChest</c> at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public void SeedCavernChestLocked(int tileX, int tileY)
    {
        ItemCatalog catalog = _itemCatalog();
        if (!ReferenceEquals(catalog, _cachedCatalog) || _cachedTable is null)
        {
            _cachedCatalog = catalog;
            _cachedTable = CavernChestLootRoller.BuildTable(catalog);
        }

        Span<StoredItemSlot> loot = stackalloc StoredItemSlot[7];
        int count = CavernChestLootRoller.Roll(_entropy, _cachedTable, tileX, tileY, _currentTick(), loot[..6]);
        uint mapId = _rollTreasureMap(tileX, tileY);
        if (mapId != 0U)
        {
            loot[count++] = new StoredItemSlot((ushort)mapId, 1);
        }

        if (count > 0)
        {
            _chests.SeedLootIfEmptyLocked(tileX, tileY, loot[..count]);
        }
    }
}

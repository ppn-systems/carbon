// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Players;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Social;
using Carbon.Items.Catalog;
using Carbon.Maps.Building.Storage;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Carbon.Simulation.ECS.Components;
using Carbon.Simulation.World;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Coordinates subterranean crypt chest boss-lock checks via spatial overlap queries and seeds
/// <c>CryptChest</c> containers using <see cref="CavernChestLootRoller"/> (ADR-077), at first placement and again after
/// the warden that guards them dies (ADR-126).
/// </summary>
internal sealed class CavernCryptCoordinator
{
    private const float CryptBossLockRadiusTiles = 22f;
    private const int NoticeRadiusTiles = 30;
    private const string WardenId = "crypt_warden";

    private readonly Func<int, int, long, uint> _rollTreasureMap;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly PlayerRegistry _players;
    private readonly ISystemNotices _notices;
    private readonly IReadOnlyDictionary<ushort, string> _monsterIds;
    private readonly Func<float> _refillHours;
    private readonly TimeProvider _time;
    private readonly List<(int X, int Y)> _refilled = new(2);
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
        Func<int, int, long, uint> rollTreasureMap,
        ChunkWorld2D chunkWorld,
        PlayerRegistry players,
        ISystemNotices notices,
        IReadOnlyDictionary<ushort, string> monsterIds,
        Func<float> refillHours,
        TimeProvider time,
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
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _notices = notices ?? throw new ArgumentNullException(nameof(notices));
        _monsterIds = monsterIds ?? throw new ArgumentNullException(nameof(monsterIds));
        _refillHours = refillHours ?? throw new ArgumentNullException(nameof(refillHours));
        _time = time ?? throw new ArgumentNullException(nameof(time));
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

    /// <summary>
    /// Fills again the empty crypt chests the dead monster guarded, when it was a warden and the refill time has passed
    /// since each chest's last fill (ADR-126 D2). Call under the world lock.
    /// </summary>
    /// <param name="archetypeId">Archetype of the monster that died.</param>
    /// <param name="home">Its home position.</param>
    public void OnMonsterDiedLocked(ushort archetypeId, Vector2 home)
    {
        if (!_monsterIds.TryGetValue(archetypeId, out string? monsterId) || !string.Equals(monsterId, WardenId, StringComparison.Ordinal))
        {
            return;
        }

        float hours = _refillHours();
        if (hours <= 0f)
        {
            return;
        }

        long due = _time.GetUtcNow().ToUnixTimeMilliseconds() - (long)(hours * 3_600_000d);
        int homeX = (int)MathF.Floor(home.X / _tileSize);
        int homeY = (int)MathF.Floor(home.Y / _tileSize);
        int radius = (int)CryptBossLockRadiusTiles;
        _refilled.Clear();
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                int tileX = homeX + dx;
                int tileY = homeY + dy;
                if ((dx * dx) + (dy * dy) <= radius * radius &&
                    _chunkWorld.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) &&
                    structure.Type == StructureKind.CryptChest &&
                    !structure.IsDestroyed &&
                    _chests.IsEmptySinceLocked(tileX, tileY, due))
                {
                    this.SeedCavernChestLocked(tileX, tileY);
                    _refilled.Add((tileX, tileY));
                }
            }
        }

        if (_refilled.Count > 0)
        {
            this.NotifyNearbyLocked();
        }
    }

    /// <summary>Fills an empty <c>CryptChest</c> at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public void SeedCavernChestLocked(int tileX, int tileY)
    {
        ItemCatalog catalog = _itemCatalog();
        if (!ReferenceEquals(catalog, _cachedCatalog) || _cachedTable is null)
        {
            _cachedCatalog = catalog;
            _cachedTable = CavernChestLootRoller.BuildTable(catalog);
        }

        long filledAt = _time.GetUtcNow().ToUnixTimeMilliseconds();
        Span<StoredItemSlot> loot = stackalloc StoredItemSlot[7];
        int count = CavernChestLootRoller.Roll(_entropy, _cachedTable, tileX, tileY, _currentTick(), filledAt, loot[..6]);
        uint mapId = _rollTreasureMap(tileX, tileY, filledAt);
        if (mapId != 0U)
        {
            loot[count++] = new StoredItemSlot((ushort)mapId, 1);
        }

        if (count > 0)
        {
            _chests.SeedLootIfEmptyLocked(tileX, tileY, loot[..count], filledAt);
        }
    }

    private void NotifyNearbyLocked()
    {
        float reach = NoticeRadiusTiles * _tileSize;
        foreach (KeyValuePair<ulong, PlayerState> pair in _players)
        {
            if (!_simulation.Entities.HasTransform(pair.Value.Entity))
            {
                continue;
            }

            Vector2 position = _simulation.Entities.GetTransform(pair.Value.Entity).Position;
            for (int i = 0; i < _refilled.Count; i++)
            {
                Vector2 chest = new((_refilled[i].X + 0.5f) * _tileSize, (_refilled[i].Y + 0.5f) * _tileSize);
                if (Vector2.DistanceSquared(position, chest) <= reach * reach)
                {
                    _notices.Queue(pair.Key, SystemNoticeKind.CryptChestRefilled, []);
                    break;
                }
            }
        }
    }
}

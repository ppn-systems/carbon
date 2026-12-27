// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Storage;
using Carbon.Contracts.Maps.Building;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Streaming;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// Which crypt chests fill again once the warden that guards them dies (ADR-126): the empty ones near its home whose
/// refill time has passed.
/// </summary>
internal sealed class CryptRefill
{
    private const string WardenId = "crypt_warden";

    private readonly IReadOnlyDictionary<ushort, string> _monsterIds;
    private readonly WorldTables _tables;
    private readonly TimeProvider _time;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly ChestContents _chests;
    private readonly CryptChestFill _fill;
    private readonly CryptRefillNews _news;
    private readonly List<(int X, int Y)> _refilled = new(2);

    /// <summary>Initializes a new instance of the <see cref="CryptRefill"/> class.</summary>
    public CryptRefill(
        IReadOnlyDictionary<ushort, string> monsterIds,
        WorldTables tables,
        TimeProvider time,
        ChunkWorld2D chunkWorld,
        ChestContents chests,
        CryptChestFill fill,
        CryptRefillNews news)
    {
        _monsterIds = monsterIds ?? throw new ArgumentNullException(nameof(monsterIds));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _chunkWorld = chunkWorld ?? throw new ArgumentNullException(nameof(chunkWorld));
        _chests = chests ?? throw new ArgumentNullException(nameof(chests));
        _fill = fill ?? throw new ArgumentNullException(nameof(fill));
        _news = news ?? throw new ArgumentNullException(nameof(news));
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

        float hours = _tables.Treasure?.Settings.CryptRefillHours ?? 0f;
        if (hours <= 0f)
        {
            return;
        }

        long due = _time.GetUtcNow().ToUnixTimeMilliseconds() - (long)(hours * 3_600_000d);
        int homeX = (int)MathF.Floor(home.X / _chunkWorld.TileSize);
        int homeY = (int)MathF.Floor(home.Y / _chunkWorld.TileSize);
        int radius = (int)CryptBossLock.RadiusTiles;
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
                    _fill.SeedLocked(tileX, tileY);
                    _refilled.Add((tileX, tileY));
                }
            }
        }

        if (_refilled.Count > 0)
        {
            _news.TellNearLocked(_refilled);
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Storage;
using Carbon.Application.World.Treasure;
using Carbon.Economy.Chests;
using Carbon.Maps.Building.Storage;
using Carbon.Primitives.Random;

namespace Carbon.Application.World.Caverns;

/// <summary>
/// What goes into a crypt chest (ADR-077, ADR-194 D5): four to six stacks from the pool of its mine's strength and, at
/// times, a treasure map. Called only under the world lock.
/// </summary>
internal sealed class CryptChestFill
{
    private readonly MapSources _maps;
    private readonly WorldTables _tables;
    private readonly TimeProvider _time;
    private readonly ChestContents _chests;
    private readonly IGameplayEntropy _entropy;
    private readonly IWorldClock _clock;
    private readonly MineStrength _strength;

    /// <summary>Initializes a new instance of the <see cref="CryptChestFill"/> class.</summary>
    public CryptChestFill(
        MapSources maps, WorldTables tables, TimeProvider time, ChestContents chests, IGameplayEntropy entropy, IWorldClock clock,
        MineStrength strength)
    {
        _maps = maps ?? throw new ArgumentNullException(nameof(maps));
        _tables = tables ?? throw new ArgumentNullException(nameof(tables));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _chests = chests ?? throw new ArgumentNullException(nameof(chests));
        _entropy = entropy ?? throw new ArgumentNullException(nameof(entropy));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _strength = strength ?? throw new ArgumentNullException(nameof(strength));
    }

    /// <summary>Fills an empty <c>CryptChest</c> at (<paramref name="tileX"/>, <paramref name="tileY"/>).</summary>
    public void SeedLocked(int tileX, int tileY)
    {
        long filledAt = _time.GetUtcNow().ToUnixTimeMilliseconds();
        Span<StoredItemSlot> loot = stackalloc StoredItemSlot[7];
        int count = 0;
        if (_tables.Treasure?.MineLoot is { } bands)
        {
            (int tier, double tiles) = _strength.At(tileX, tileY);
            count = CavernChestLootRoller.Roll(
                _entropy, bands.For(tier, tiles).Crypt, GameplayDomain.ChestLoot, (4, 6), tileX, tileY, _clock.CurrentTick,
                filledAt, loot[..6]);
        }

        uint mapId = _maps.RollCryptChestMapLocked(tileX, tileY, filledAt);
        if (mapId != 0U)
        {
            loot[count++] = new StoredItemSlot((ushort)mapId, 1);
        }

        if (count > 0)
        {
            _chests.SeedLootIfEmptyLocked(tileX, tileY, loot[..count], filledAt);
        }
    }
}

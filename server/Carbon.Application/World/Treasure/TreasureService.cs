// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.World.Commerce;
using Carbon.Application.World.Entropy;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Parties;
using Carbon.Application.World.Replication;
using Carbon.Creatures;
using Carbon.Maps.Streaming;
using Carbon.Simulation.World;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Persistence;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Loot;
using Carbon.Application.World.Players;
using Carbon.Application.World.Replication.Messages;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Scaling;
using Carbon.Creatures.Spawning;
using Carbon.Economy.Currency;
using Carbon.Economy.Treasure;
using Carbon.Items.Containers;
using Carbon.Primitives.Random;
using Carbon.Simulation.ECS;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World.Treasure;

/// <summary>Treasure maps (ADR-088): use a map, search the circle, dig, beat the guards. The tile never leaves the server.</summary>
internal sealed class TreasureService : IFishedMaps, IGuardedMonsters
{
    /// <summary>World units a digger may be nudged before it counts as moving.</summary>
    private const float DigDriftTolerance = 2f;

    /// <summary>Seconds between using a map and the circle, long enough to hide how long the search took.</summary>
    private const float TreasureStudySeconds = 2f;

    /// <summary>No structure may stand this close to a treasure.</summary>
    private const int TreasureBuildingMarginTiles = 8;

    private readonly Dictionary<Guid, TreasureHunt> _hunts = [];
    private readonly Dictionary<Guid, TreasureSearch> _treasureSearches = [];
    private readonly Dictionary<Guid, Task> _treasureLoads = [];

    // Who was told the world they are in, by the connection that was told: a resumed player is told again.
    private readonly ConditionalWeakTable<PlayerState, StrongBox<ulong>> _shown = [];
    private readonly HashSet<Entity> _treasureGuards = [];
    private readonly List<Guid> _treasureScratch = new(4);
    private readonly TreasureHuntLedger _treasureLedger;
    private ulong _treasureNonce;

    private readonly Lock _gate;
    private readonly PlayerRegistry _players;
    private readonly WorldSimulation _simulation;
    private readonly ChunkWorld2D _chunkWorld;
    private readonly Dictionary<ulong, NpcActorProfile> _actorsByNetworkId;
    private readonly CreatureSystems _creatures;
    private readonly MonsterCatalog _creatureCatalog;
    private readonly WorldTables _tables;
    private readonly GameplayEntropy _entropy;
    private readonly OutboundTickBuffer _outbound;
    private readonly GroundLootService _groundLoot;
    private readonly EconomyService _commerce;
    private readonly PartyShare _partyShare;
    private readonly ILogger _logger;
    private readonly string _worldId;
    private readonly WorldKind _worldKind;
    private readonly float _tileSize;
    private readonly ushort _tickRate;
    private readonly float _frequency;
    private readonly uint _guardLayer;
    private readonly uint _targetLayer;
    private readonly IWorldClock _clock;
    private readonly ICharacterChanges _characters;
    private readonly IBagLocks _bags;
    private readonly IPlayerDeeds _deeds;

    public TreasureService(
        Lock gate,
        PlayerRegistry players,
        WorldSimulation simulation,
        ChunkWorld2D chunkWorld,
        Dictionary<ulong, NpcActorProfile> actorsByNetworkId,
        CreatureSystems creatures,
        MonsterCatalog creatureCatalog,
        WorldTables tables,
        GameplayEntropy entropy,
        OutboundTickBuffer outbound,
        GroundLootService groundLoot,
        EconomyService commerce,
        PartyShare partyShare,
        TreasureHuntLedger ledger,
        ILogger logger,
        string worldId,
        WorldKind worldKind,
        float tileSize,
        ushort tickRate,
        float frequency,
        uint guardLayer,
        uint targetLayer,
        IWorldClock clock,
        ICharacterChanges characters,
        IBagLocks bags,
        IPlayerDeeds deeds)
    {
        _gate = gate;
        _players = players;
        _simulation = simulation;
        _chunkWorld = chunkWorld;
        _actorsByNetworkId = actorsByNetworkId;
        _creatures = creatures;
        _creatureCatalog = creatureCatalog;
        _tables = tables;
        _entropy = entropy;
        _outbound = outbound;
        _groundLoot = groundLoot;
        _commerce = commerce;
        _partyShare = partyShare;
        _treasureLedger = ledger;
        _logger = logger;
        _worldId = worldId;
        _worldKind = worldKind;
        _tileSize = tileSize;
        _tickRate = tickRate;
        _frequency = frequency;
        _guardLayer = guardLayer;
        _targetLayer = targetLayer;
        _clock = clock;
        _characters = characters;
        _bags = bags;
        _deeds = deeds;
    }

    /// <summary>
    /// Digs or gives the hunt up. Synchronous form used by the tick and tests; handlers queue
    /// it for the tick. A refused request changes nothing.
    /// </summary>
    public OpStatus TryTreasureAction(ulong connectionId, TreasureAction action)
    {
        lock (_gate)
        {
            if (action is not (TreasureAction.Dig or TreasureAction.GiveUp))
            {
                return OpStatus.Invalid;
            }

            if (_tables.Economy?.Treasure is not { } table ||
                !_players.TryGetByConnection(connectionId, out PlayerState? state) ||
                !_simulation.Entities.HasTransform(state.Entity) || !_simulation.Entities.HasHealth(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (!_hunts.TryGetValue(state.SourceCharacter.Id, out TreasureHunt? hunt))
            {
                return OpStatus.NotFound;
            }

            if (action == TreasureAction.GiveUp)
            {
                this.DespawnGuardsLocked(hunt);
                _ = _hunts.Remove(state.SourceCharacter.Id);
                _treasureLedger.DeleteLocked(state.SourceCharacter.Id);
                this.QueueTreasureStatusLocked(connectionId, TreasureEvent.Abandoned, null);
                return OpStatus.Ok;
            }

            if (state.IsDead || _worldKind != WorldKind.Overworld)
            {
                return OpStatus.Forbidden;
            }

            if (hunt.DigEndTick != 0UL || hunt.IsGuarded || _bags.IsBagLocked(connectionId))
            {
                return OpStatus.Conflict;
            }

            hunt.DigEndTick = _clock.CurrentTick + (ulong)MathF.Ceiling(table.Settings.DigSeconds * _tickRate);
            hunt.DigOrigin = _simulation.Entities.GetTransform(state.Entity).Position;
            hunt.DigHealth = _simulation.Entities.GetHealth(state.Entity).Current;
            this.QueueTreasureStatusLocked(connectionId, TreasureEvent.Digging, hunt);
            return OpStatus.Ok;
        }
    }

    /// <summary>Tests: waits for pending hunt loads and site searches.</summary>
    internal async Task WaitForTreasureWorkAsync()
    {
        List<Task> work = [];
        lock (_gate)
        {
            work.AddRange(_treasureLoads.Values);
            foreach (TreasureSearch search in _treasureSearches.Values)
            {
                work.Add(search.Site);
            }
        }

        await Task.WhenAll(work).ConfigureAwait(false);
    }

    /// <summary>Tests: the secret hunt of a character.</summary>
    internal TreasureHunt? FindHunt(Guid characterId) => _hunts.GetValueOrDefault(characterId);

    /// <summary>Whether the item is a treasure map and this world is not the one hunts run in (ADR-088).</summary>
    public bool IsMapOutOfPlace(uint itemId) =>
        _worldKind != WorldKind.Overworld && _tables.Economy?.Treasure is { } table && table.TryGetMap(itemId, out _);

    public bool TryUseTreasureMapLocked(PlayerState state, uint itemId)
    {
        if (_tables.Economy?.Treasure is not { } table || !table.TryGetMap(itemId, out TreasureMap map))
        {
            return false;
        }

        Guid id = state.SourceCharacter.Id;
        ulong connectionId = state.Session.ConnectionId;
        if (_hunts.TryGetValue(id, out TreasureHunt? running))
        {
            // ADR-088 D4: one hunt at a time.
            this.QueueTreasureStatusLocked(connectionId, TreasureEvent.Circle, running);
            return true;
        }

        if (_worldKind != WorldKind.Overworld || _treasureSearches.ContainsKey(id) || _treasureLoads.ContainsKey(id) ||
            _treasureLedger.HasPaymentLocked(id) || _bags.IsBagLocked(connectionId) || !_simulation.Entities.HasTransform(state.Entity))
        {
            return true;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        int x = (int)MathF.Floor(position.X / _tileSize);
        int y = (int)MathF.Floor(position.Y / _tileSize);
        _treasureSearches.Add(id, new TreasureSearch
        {
            ConnectionId = connectionId,
            MapItemId = itemId,
            Tier = map.Tier,
            PlayerX = x,
            PlayerY = y,
            ReadyTick = _clock.CurrentTick + (ulong)(TreasureStudySeconds * _tickRate),
            Site = this.StartSiteSearchAsync(table, state.Session.PlayerNetworkId, x, y),
        });
        this.QueueTreasureStatusLocked(connectionId, TreasureEvent.Searching, null);
        return true;
    }

    private Task<(int X, int Y)?> StartSiteSearchAsync(TreasureTable table, ulong ownerId, int x, int y)
    {
        ulong seed = this.CreateTreasureRandomLocked(_entropy, ownerId).NextULong();
        Carbon.Maps.Generators.IWorldGenerator generator = _chunkWorld.Generator;
        float frequency = _frequency;
        int margin = _creatures.Spawner.VillageSafeMarginTiles;
        TreasureDocument settings = table.Settings;
        return Task.Run(() => TreasureSiteSearch.Find(
            (tx, ty) => generator.SampleTile(tx, ty, frequency),
            (tx, ty) => generator.Landmarks is { } landmarks && landmarks.IsNearAny(tx, ty, margin),
            x,
            y,
            settings.MinDistanceTiles,
            settings.MaxDistanceTiles,
            seed));
    }

    private DeterministicRandom CreateTreasureRandomLocked(IGameplayEntropy entropy, ulong ownerId) =>
        entropy.KeyAt(_clock.CurrentTick).CreateRandom(GameplayDomain.Treasure, _clock.CurrentTick, ownerId, ++_treasureNonce);

    /// <summary>Loads the entering character's hunt. Call outside the world lock.</summary>
    public void StartTreasureLoad(ulong connectionId, PlayerState state)
    {
        if (_worldKind != WorldKind.Overworld || state is null)
        {
            return;
        }

        Guid id = state.SourceCharacter.Id;
        TaskCompletionSource done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            _treasureLoads[id] = done.Task;
        }

        _ = this.LoadTreasureAsync(connectionId, id, done);
    }

    private async Task LoadTreasureAsync(ulong connectionId, Guid id, TaskCompletionSource done)
    {
        try
        {
            TreasureHuntRecord? record = await _treasureLedger.LoadAsync(id).ConfigureAwait(false);
            lock (_gate)
            {
                if (record is not null && record.WorldId == _worldId &&
                    _players.TryGetByConnection(connectionId, out PlayerState? state) && state.SourceCharacter.Id == id)
                {
                    TreasureHunt hunt = new(record);
                    _hunts[id] = hunt;

                    // A client that does not know its world yet is shown it by ShowLocked.
                    if (_shown.TryGetValue(state, out StrongBox<ulong>? shown) && shown.Value == connectionId)
                    {
                        this.QueueTreasureStatusLocked(connectionId, TreasureEvent.Circle, hunt);
                    }
                }

                // Only its own marker: the load of a newer visit may still be running.
                if (_treasureLoads.TryGetValue(id, out Task? current) && current == done.Task)
                {
                    _ = _treasureLoads.Remove(id);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Stays in _treasureLoads, so no map can be used over a hunt that was not read.
            _logger.LogWarning(ex, "Loading the treasure hunt of character {CharacterId} failed.", id);
        }
        finally
        {
            done.SetResult();
        }
    }

    /// <summary>The player's client knows the world: shows it the circle of a hunt that is loaded.</summary>
    public void ShowLocked(PlayerState state)
    {
        _shown.AddOrUpdate(state, new StrongBox<ulong>(state.Session.ConnectionId));
        if (_hunts.TryGetValue(state.SourceCharacter.Id, out TreasureHunt? hunt))
        {
            this.QueueTreasureStatusLocked(state.Session.ConnectionId, TreasureEvent.Circle, hunt);
        }
    }

    public void LeaveTreasureLocked(Guid characterId)
    {
        _ = _treasureSearches.Remove(characterId);
        if (_hunts.Remove(characterId, out TreasureHunt? hunt))
        {
            this.DespawnGuardsLocked(hunt);
        }
    }

    /// <summary>Finishes searches and digs, watches the guards and drops saved payments. Runs once per tick.</summary>
    public void StepTreasureLocked()
    {
        if (_tables.Economy?.Treasure is not { } table)
        {
            return;
        }

        if (_treasureSearches.Count > 0)
        {
            this.StepTreasureSearchesLocked(table);
        }

        if (_hunts.Count > 0)
        {
            _treasureScratch.Clear();
            foreach (KeyValuePair<Guid, TreasureHunt> pair in _hunts)
            {
                if (!this.StepHuntLocked(table, pair.Key, pair.Value))
                {
                    _treasureScratch.Add(pair.Key);
                }
            }

            for (int i = 0; i < _treasureScratch.Count; i++)
            {
                _ = _hunts.Remove(_treasureScratch[i]);
            }
        }

        while (_treasureLedger.PayableCount > 0 && _treasureLedger.TryDequeuePayableLocked(out TreasurePayment? payment))
        {
            this.DropTreasureLocked(table, payment!);
        }
    }

    private void StepTreasureSearchesLocked(TreasureTable table)
    {
        _treasureScratch.Clear();
        foreach (KeyValuePair<Guid, TreasureSearch> pair in _treasureSearches)
        {
            if (_clock.CurrentTick >= pair.Value.ReadyTick && pair.Value.Site.IsCompleted)
            {
                _treasureScratch.Add(pair.Key);
            }
        }

        for (int i = 0; i < _treasureScratch.Count; i++)
        {
            Guid id = _treasureScratch[i];
            TreasureSearch search = _treasureSearches[id];
            if (!_players.TryGetByConnection(search.ConnectionId, out PlayerState? state))
            {
                _ = _treasureSearches.Remove(id);
                continue;
            }

            // A trade, duel or vault commit holds the bag: the map is taken once it is known.
            if (_bags.IsBagLocked(search.ConnectionId))
            {
                continue;
            }

            (int X, int Y)? site = search.Site.IsCompletedSuccessfully ? search.Site.Result : null;
            if (site is { } found && this.IsNearStructureLocked(found.X, found.Y) && ++search.Attempts < 3)
            {
                search.Site = this.StartSiteSearchAsync(table, state.Session.PlayerNetworkId, search.PlayerX, search.PlayerY);
                continue;
            }

            _ = _treasureSearches.Remove(id);
            if (site is not { } tile || this.IsNearStructureLocked(tile.X, tile.Y) || !this.TryConsumeMapLocked(state, search.MapItemId))
            {
                this.QueueTreasureStatusLocked(search.ConnectionId, TreasureEvent.NoSite, null);
                continue;
            }

            // Rolled once and stored, so asking again cannot average the offset away (ADR-088 D5).
            DeterministicRandom random = this.CreateTreasureRandomLocked(_entropy, state.Session.PlayerNetworkId);
            float angle = random.NextFloat() * MathF.Tau;
            float reach = MathF.Sqrt(random.NextFloat()) * (table.Settings.CircleRadiusTiles - 2);
            TreasureHuntRecord record = new(
                id,
                search.Tier,
                _worldId,
                tile.X,
                tile.Y,
                tile.X + (int)MathF.Round(MathF.Cos(angle) * reach),
                tile.Y + (int)MathF.Round(MathF.Sin(angle) * reach));
            TreasureHunt hunt = new(record);
            _hunts[id] = hunt;
            _treasureLedger.UpsertLocked(record);
            this.QueueTreasureStatusLocked(search.ConnectionId, TreasureEvent.Circle, hunt);
        }
    }

    private bool IsNearStructureLocked(int tileX, int tileY)
    {
        for (int y = tileY - TreasureBuildingMarginTiles; y <= tileY + TreasureBuildingMarginTiles; y++)
        {
            for (int x = tileX - TreasureBuildingMarginTiles; x <= tileX + TreasureBuildingMarginTiles; x++)
            {
                if (_chunkWorld.Buildings.TryGetStructure(x, y, out _))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryConsumeMapLocked(PlayerState state, uint itemId)
    {
        for (byte i = 0; i < state.Inventory.Capacity; i++)
        {
            if (state.Inventory.GetSlot(i).ItemId == itemId && state.Inventory.TryConsumeOne(i, out ItemSlot updated))
            {
                _outbound.Pending.SlotChanges.Add(new OutboundSlotChange(state.Session.ConnectionId, i, updated));
                _characters.MarkDirty(state, inventoryChanged: true);
                return true;
            }
        }

        return false;
    }

    // Returns false when the hunt was won and leaves the live set.
    private bool StepHuntLocked(TreasureTable table, Guid characterId, TreasureHunt hunt)
    {
        PlayerState? state = _players.FindByCharacter(characterId);
        if (state is null || !_simulation.Entities.HasTransform(state.Entity) || !_simulation.Entities.HasHealth(state.Entity))
        {
            return true;
        }

        ulong connectionId = state.Session.ConnectionId;
        if (hunt.IsGuarded)
        {
            return this.StepGuardsLocked(table, state, hunt);
        }

        if (hunt.DigEndTick == 0UL)
        {
            return true;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        float health = _simulation.Entities.GetHealth(state.Entity).Current;
        if (state.IsDead || health < hunt.DigHealth || _bags.IsBagLocked(connectionId) ||
            Vector2.DistanceSquared(position, hunt.DigOrigin) > DigDriftTolerance * DigDriftTolerance)
        {
            hunt.DigEndTick = 0UL;
            this.QueueTreasureStatusLocked(connectionId, TreasureEvent.DigCancelled, hunt);
            return true;
        }

        hunt.DigHealth = health;
        if (_clock.CurrentTick < hunt.DigEndTick)
        {
            return true;
        }

        hunt.DigEndTick = 0UL;
        TreasureDocument settings = table.Settings;
        float tiles = Vector2.Distance(position, this.TileCentre(hunt.Record.TileX, hunt.Record.TileY)) / _tileSize;
        if (tiles <= settings.FindRadiusTiles)
        {
            TreasureEvent raised = this.TryRaiseGuardsLocked(table, state, hunt) ? TreasureEvent.Guarded : TreasureEvent.DigCancelled;
            this.QueueTreasureStatusLocked(connectionId, raised, hunt);
            return true;
        }

        TreasureEvent answer = tiles <= settings.VeryNearTiles
            ? TreasureEvent.VeryNear
            : tiles <= settings.NearTiles ? TreasureEvent.Near : TreasureEvent.Far;
        this.QueueTreasureStatusLocked(connectionId, answer, hunt);
        return true;
    }

    private bool StepGuardsLocked(TreasureTable table, PlayerState state, TreasureHunt hunt)
    {
        bool lost = false;
        for (int i = hunt.Guards.Count - 1; i >= 0; i--)
        {
            Entity guard = hunt.Guards[i];
            bool alive = _simulation.Entities.IsAlive(guard);
            if (alive && !(_simulation.Entities.HasHealth(guard) && _simulation.Entities.GetHealth(guard).IsDead))
            {
                continue;
            }

            // Removed by something else than a death: not a kill.
            lost |= !alive;
            _ = _treasureGuards.Remove(guard);
            hunt.Guards.RemoveAt(i);
        }

        ulong connectionId = state.Session.ConnectionId;
        if (!lost && hunt.Guards.Count == 0)
        {
            // Won, but nothing is paid while the player's saves are held (ADR-085 D5).
            if (_bags.IsBagLocked(connectionId))
            {
                return true;
            }

            Guid id = hunt.Record.CharacterId;
            _treasureLedger.DeleteLocked(
                id,
                new TreasurePayment(id, state.Session.PlayerNetworkId, hunt.Record.Tier, hunt.Record.TileX, hunt.Record.TileY));
            _deeds.RecordDeed(state, AchievementDeed.TreasureFound, hunt.Record.Tier);
            _ = Task.Run(this.FlushTreasureSafeAsync);
            return false;
        }

        Vector2 position = _simulation.Entities.GetTransform(state.Entity).Position;
        float leash = table.Settings.GuardLeashTiles * _tileSize;
        bool away = Vector2.DistanceSquared(position, this.TileCentre(hunt.Record.TileX, hunt.Record.TileY)) > leash * leash;
        hunt.AwaySinceTick = !away ? 0UL : hunt.AwaySinceTick == 0UL ? _clock.CurrentTick : hunt.AwaySinceTick;

        // ADR-088 D3: death or too long away sends the guards off; the hunt stays.
        if (lost || state.IsDead ||
            (away && _clock.CurrentTick - hunt.AwaySinceTick >= (ulong)(table.Settings.GuardAwaySeconds * _tickRate)))
        {
            this.DespawnGuardsLocked(hunt);
            this.QueueTreasureStatusLocked(connectionId, TreasureEvent.GuardsGone, hunt);
        }

        return true;
    }

    // False, with no guard left behind, when too few could be raised: an unguarded treasure is never paid (ADR-088 D2).
    private bool TryRaiseGuardsLocked(TreasureTable table, PlayerState state, TreasureHunt hunt)
    {
        DeterministicRandom random = this.CreateTreasureRandomLocked(_entropy, state.Session.PlayerNetworkId);
        int wanted = random.NextInt(table.Settings.MinGuards, table.Settings.MaxGuards + 1);
        Vector2 centre = this.TileCentre(hunt.Record.TileX, hunt.Record.TileY);
        for (int attempt = 0; attempt < 96 && hunt.Guards.Count < wanted; attempt++)
        {
            float angle = random.NextFloat() * MathF.Tau;
            float radius = (2f + (attempt / 12) + random.NextFloat()) * _tileSize;
            Vector2 position = centre + new Vector2(MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            if (_creatures.Spawner.TryPickForGroup(position, random.NextFloat(), out ushort index, out float distance))
            {
                this.SpawnGuardLocked(hunt, index, position, distance);
            }
        }

        // Too little open ground around: the rest rise on the treasure itself.
        while (hunt.Guards.Count < table.Settings.MinGuards &&
            _creatures.Spawner.TryPickAnySpecies(centre, random.NextFloat(), out ushort index, out float distance))
        {
            this.SpawnGuardLocked(hunt, index, centre, distance);
        }

        if (hunt.Guards.Count < table.Settings.MinGuards)
        {
            this.DespawnGuardsLocked(hunt);
            return false;
        }

        hunt.IsGuarded = true;
        hunt.AwaySinceTick = 0UL;
        return true;
    }

    private void SpawnGuardLocked(TreasureHunt hunt, ushort index, Vector2 position, float originDistance)
    {
        MonsterDefinition def = _creatureCatalog.GetDefinition(index);
        ScaledMonsterStats stats = _creatures.Spawner.Scaling.Compute(originDistance, _creatures.Spawner.IsNight, def);
        Entity guard = MonsterFactory.Spawn(
            _simulation, _creatureCatalog, index, position, in stats, _guardLayer, _targetLayer, rankOverride: MonsterRank.Normal);
        hunt.Guards.Add(guard);
        _ = _treasureGuards.Add(guard);
    }

    private void DespawnGuardsLocked(TreasureHunt hunt)
    {
        for (int i = 0; i < hunt.Guards.Count; i++)
        {
            _ = _treasureGuards.Remove(hunt.Guards[i]);
            if (_simulation.Entities.IsAlive(hunt.Guards[i]))
            {
                _simulation.DespawnEntity(hunt.Guards[i]);
            }
        }

        hunt.Guards.Clear();
        hunt.IsGuarded = false;
        hunt.AwaySinceTick = 0UL;
    }

    public bool IsTreasureGuardLocked(Entity entity) => _treasureGuards.Contains(entity);

    public bool IsTreasureGuardLocked(ulong monsterNetworkId) =>
        _treasureGuards.Count > 0 &&
        _simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity entity) &&
        _treasureGuards.Contains(entity);

    public bool TryTakeKilledGuardLocked(ulong monsterNetworkId)
    {
        if (!this.IsTreasureGuardLocked(monsterNetworkId) ||
            !_simulation.TryGetEntityByNetworkId(monsterNetworkId, out Entity guard))
        {
            return false;
        }

        _ = _treasureGuards.Remove(guard);
        foreach (TreasureHunt hunt in _hunts.Values)
        {
            _ = hunt.Guards.Remove(guard);
        }

        _ = _actorsByNetworkId.Remove(monsterNetworkId);
        return true;
    }

    private void DropTreasureLocked(TreasureTable table, TreasurePayment payment)
    {
        if (_tables.Economy is not { } economy)
        {
            return;
        }

        DeterministicRandom random = this.CreateTreasureRandomLocked(_entropy, payment.NetworkId);
        Span<TreasureDrop> drops = stackalloc TreasureDrop[TreasureTable.MaxDrops];
        int count = table.Roll(table.MapOfTier(payment.Tier), ref random, drops, out long gold);
        PlayerState? state = _players.FindByCharacter(payment.CharacterId);
        LootClaim claim = LootClaim.FromRules(
            economy.Config.GroundLoot,
            payment.CharacterId,
            state?.Session.PlayerNetworkId ?? payment.NetworkId,
            _clock.CurrentTick,
            _tickRate);
        Vector2 centre = this.TileCentre(payment.TileX, payment.TileY);
        for (int i = 0; i < count; i++)
        {
            float angle = i * MathF.Tau / count;
            ItemSlot item = new(drops[i].ItemId, (ushort)drops[i].Quantity);
            _groundLoot.SpawnClaimed(centre + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 18f), in item, in claim);
        }

        _groundLoot.SpawnCurrency(centre, CurrencyKind.Gold, gold, in claim, CurrencyReason.Treasure);
        if (state is not null)
        {
            this.QueueTreasureStatusLocked(state.Session.ConnectionId, TreasureEvent.Found, null);
        }
    }

    public void TryDropTreasureMapLocked(PlayerState attacker, int attackerStage, in NpcActorProfile meta, ulong monsterNetworkId, Vector2 position)
    {
        if (_tables.Economy?.Treasure is not { } table || meta.Rank < MonsterRank.Elite)
        {
            return;
        }

        DeterministicRandom random = this.CreateTreasureRandomLocked(_entropy, monsterNetworkId);
        bool isBoss = meta.Rank == MonsterRank.Boss;
        if (random.NextFloat() >= (isBoss ? table.Settings.BossMapChance : table.Settings.EliteMapChance) ||
            !_commerce.ShouldDropFallbackLoot(attackerStage, meta.Level, isBoss, ref random))
        {
            return;
        }

        this.DropTreasureMapLocked(_partyShare.NextLootOwner(attacker), table.MapForLevel(meta.Level).ItemId, position);
    }

    public void TryFishUpMap(PlayerState state, Vector2 position)
    {
        if (_tables.Economy?.Treasure is not { } table)
        {
            return;
        }

        DeterministicRandom random = this.CreateTreasureRandomLocked(_entropy, state.Session.PlayerNetworkId);
        if (random.NextFloat() < table.Settings.FishingMapChance)
        {
            this.DropTreasureMapLocked(state, table.MapForLevel(_creatures.Spawner.GetAreaLevel(position)).ItemId, position);
        }
    }

    public uint RollCryptTreasureMapLocked(int tileX, int tileY, long filledAtUnixMs)
    {
        if (_tables.Economy?.Treasure is not { } table)
        {
            return 0U;
        }

        // ADR-126 D4: the fill time is in the key, so two fills of one chest roll apart.
        DeterministicRandom random = _entropy.KeyAt(_clock.CurrentTick).CreateRandom(
            GameplayDomain.Treasure, (ulong)filledAtUnixMs, (ulong)Carbon.Maps.Data.Chunk2D.PackKey(tileX, tileY));
        return random.NextFloat() < table.Settings.CryptChestMapChance
            ? table.MapForLevel(_creatures.Spawner.GetAreaLevel(this.TileCentre(tileX, tileY))).ItemId
            : 0U;
    }

    private void DropTreasureMapLocked(PlayerState owner, uint itemId, Vector2 position)
    {
        LootClaim claim = LootClaim.FromRules(
            _tables.Economy!.Config.GroundLoot,
            owner.SourceCharacter.Id,
            owner.Session.PlayerNetworkId,
            _clock.CurrentTick,
            _tickRate);
        ItemSlot map = new(itemId, 1);
        _groundLoot.SpawnClaimed(position + new Vector2(-10f, 8f), in map, in claim);
    }

    private Vector2 TileCentre(int tileX, int tileY) => new((tileX + 0.5f) * _tileSize, (tileY + 0.5f) * _tileSize);

    private void QueueTreasureStatusLocked(ulong connectionId, TreasureEvent treasureEvent, TreasureHunt? hunt) =>
        _outbound.Pending.TreasureStatuses.Add(new OutboundTreasureStatus(
            connectionId,
            treasureEvent,
            hunt?.Record.Tier ?? 0,
            hunt?.Record.CentreX ?? 0,
            hunt?.Record.CentreY ?? 0,
            hunt is null ? (ushort)0 : (ushort)(_tables.Economy?.Treasure?.Settings.CircleRadiusTiles ?? 0)));

    public async Task FlushTreasureAsync(CancellationToken ct)
    {
        await _treasureLedger.EnterAsync(ct).ConfigureAwait(false);
        try
        {
            TreasureHuntLedger.Batch batch;
            lock (_gate)
            {
                batch = _treasureLedger.CollectLocked();
            }

            await _treasureLedger.SaveAsync(batch, ct).ConfigureAwait(false);
        }
        finally
        {
            _treasureLedger.Exit();
        }
    }

    private async Task FlushTreasureSafeAsync()
    {
        try
        {
            await this.FlushTreasureAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Saving a won treasure hunt failed; the next flush retries before it pays.");
        }
    }
}

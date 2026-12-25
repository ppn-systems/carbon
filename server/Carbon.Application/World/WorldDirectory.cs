// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.Bounties;
using Carbon.Application.World.Codex;
using Carbon.Application.World.FastTravel;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps.S2C;
using Carbon.Data.Registry;
using Carbon.Economy;
using Carbon.Items.Containers;
using Carbon.Progression.Races;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Hydrology;
using Carbon.Maps.Networking;
using Carbon.Maps.Props;
using Carbon.Maps.Worlds;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Maps.Props.Growth;
using Carbon.Abstractions.World.Admin;
using Carbon.Progression.Skills;
using Carbon.Progression.Config;

namespace Carbon.Application.World;

/// <summary>
/// Multi-world coordinator hosting concurrent <see cref="AuthoritativeWorld"/> instances (e.g. Skyhaven and Overworld),
/// routing per-connection commands and executing atomic cross-world portal transfers (ADR-050).
/// </summary>
public sealed partial class WorldDirectory : IAuthoritativeWorld, IWorldZoneTransferService, INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector
{
    private readonly ShutdownDoors _shutdownDoors;
    private readonly Dictionary<string, AuthoritativeWorld> _worlds;
    private readonly List<AuthoritativeWorld> _worldList;
    private readonly Dictionary<string, IReadOnlyList<WorldPortalLink>> _portals;
    private readonly ConcurrentDictionary<ulong, string> _connectionWorld = new();
    private readonly WorldDirectoryTradeRouter _tradeRouter;
    private readonly WorldDirectorySmeltingRouter _smeltingRouter;
    private readonly WorldDirectoryStorageRouter _storageRouter;
    private readonly WorldDirectoryPlayerTradeRouter _playerTradeRouter;
    private readonly WorldDirectoryDuelRouter _duelRouter;
    private readonly WorldDirectoryBountyRouter _bountyRouter;
    private readonly WorldFastTravelRouter _fastTravelRouter;
    private readonly BountyService? _sharedBounties;
    private readonly Bounties.BountyProgressBook _sharedBountyProgress = new();
    private readonly CodexTransferCache _sharedCodexCache = new();
    private readonly Seasons.SeasonSwitch _sharedSeasonSwitch = new();
    private readonly Persistence.FlushTurns _flushes = new();
    private readonly Persistence.CharacterWriteLedger _characterWrites = new();
    private readonly Combat.CooldownLedger _cooldowns = new();

    // A character is taken out of one world and put into another in one step, so it is never read or live twice.
    private readonly Lock _entry = new();
    private readonly Construction.BuildRights _buildRights = new();
    private readonly Rift.RiftPayouts _riftPayouts = new();
    private readonly Carbon.Creatures.Definitions.MonsterCatalog? _sharedCreatureCatalog;
    private readonly Carbon.Creatures.Spawning.Config.SpawningConfig? _sharedSpawning;
    private readonly string _defaultWorldId;
    private readonly IReadOnlyList<string> _worldIds;
    private string? _debugEntryWorldId;
    private readonly Microsoft.Extensions.Logging.ILogger? _logger;

    /// <summary>Initializes a new <see cref="WorldDirectory"/> from a catalog and per-template dependency builder.</summary>
    public WorldDirectory(
        WorldTemplateCatalog catalog,
        Func<WorldTemplate, AuthoritativeWorldDependencies> dependencyFactory)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(dependencyFactory);

        _worlds = new Dictionary<string, AuthoritativeWorld>(catalog.All.Count, StringComparer.OrdinalIgnoreCase);
        _worldList = new List<AuthoritativeWorld>(catalog.All.Count);

        _portals = new Dictionary<string, IReadOnlyList<WorldPortalLink>>(catalog.All.Count, StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < catalog.All.Count; i++)
        {
            _portals[catalog.All[i].WorldId] = catalog.All[i].Portals;
        }

        AuthoritativeWorldDependencies[] allDeps = new AuthoritativeWorldDependencies[catalog.All.Count];
        AuthoritativeWorldDependencies? firstDeps = null;
        for (int i = 0; i < catalog.All.Count; i++)
        {
            WorldTemplate template = catalog.All[i];
            AuthoritativeWorldDependencies deps = dependencyFactory(template) with
            {
                WorldId = template.WorldId,
                WorldKind = template.WorldKind,
                GeneratorKind = template.GeneratorKind,
                TileSize = template.TileSize,
                Frequency = template.Frequency,
                CharacterWrites = _characterWrites,
                SharedCooldowns = _cooldowns,
                SharedSeasonSwitch = _sharedSeasonSwitch,
                SharedBuildRights = _buildRights,
                SharedRiftPayouts = _riftPayouts,
            };
            allDeps[i] = deps;
            firstDeps ??= deps;
        }

        _defaultWorldId = catalog.StarterDefault.WorldId;
        _sharedCreatureCatalog = firstDeps?.Creatures?.Catalog;
        _sharedSpawning = firstDeps?.Creatures?.Spawning;
        if (firstDeps?.BountyStore is { } sharedBountyStore && allDeps.Length > 0)
        {
            Entropy.GameplayEntropy entropy = firstDeps.Entropy ?? Entropy.GameplayEntropy.CreateEphemeral(firstDeps.TickRate);
            BountyBoardPolicy policy = BountyBoardPolicy.FromCatalogs(_sharedCreatureCatalog, firstDeps.Economy?.Items, _sharedSpawning);
            _sharedBounties = new BountyService(entropy, sharedBountyStore, policy);
        }

        AuthoritativeWorld?[] orderedWorlds = new AuthoritativeWorld?[catalog.All.Count];
        Dictionary<(ulong Seed, float Frequency, float TileSize), Carbon.Maps.Caverns.CaveEntranceResolver> caveResolvers = new();

        for (int i = 0; i < catalog.All.Count; i++)
        {
            if (string.Equals(catalog.All[i].GeneratorKind, WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            AuthoritativeWorldDependencies deps = allDeps[i] with { SharedCodexCache = _sharedCodexCache };
            if (_sharedBounties is not null)
            {
                deps = deps with { SharedBountyService = _sharedBounties, SharedBountyProgress = _sharedBountyProgress };
            }

            AuthoritativeWorld world = new(deps);
            orderedWorlds[i] = world;
            if (world.CaveResolver is { } resolver)
            {
                _ = caveResolvers.TryAdd((world.WorldSeed, world.Frequency, world.TileSize), resolver);
            }
        }

        for (int i = 0; i < catalog.All.Count; i++)
        {
            if (orderedWorlds[i] is not null)
            {
                continue;
            }

            AuthoritativeWorldDependencies deps = allDeps[i];
            _ = caveResolvers.TryGetValue(
                (deps.WorldSeed, deps.Frequency, deps.TileSize),
                out Carbon.Maps.Caverns.CaveEntranceResolver? sharedCaves);
            deps = deps with
            {
                SharedBountyService = _sharedBounties,
                SharedBountyProgress = _sharedBounties is null ? null : _sharedBountyProgress,
                SharedCaveResolver = sharedCaves,
                SharedCodexCache = _sharedCodexCache,
            };
            orderedWorlds[i] = new AuthoritativeWorld(deps);
        }

        for (int i = 0; i < orderedWorlds.Length; i++)
        {
            AuthoritativeWorld world = orderedWorlds[i]!;
            _worlds[world.WorldId] = world;
            _worldList.Add(world);
        }

        _logger = firstDeps?.Logger;
        _shutdownDoors = firstDeps?.Doors ?? new ShutdownDoors();
        this.AttachTower();
        this.AttachRift();
        _fastTravelRouter = new WorldFastTravelRouter(
            this.ResolveForConnection,
            () => this.DefaultWorld,
            _worldList,
            _worlds,
            // Every journey the router starts is the player's own, which the dead may not take.
            (connection, world, portal, position, notify, token) => this.ExecuteWorldTransferAsync(connection, world, portal, position, notify, token, refuseDead: true));
        WorldBoss.BossClaimBoard bossClaims = new();
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].BossClaims = bossClaims;
            _worldList[i].StoredBests = this;
            _worldList[i].SetHomeRecallCallback(_fastTravelRouter.ExecuteHomeRecallAsync);
            _worldList[i].WorldBossNotices = this.NotifyEveryWorld;
        }
        string[] ids = new string[_worldList.Count];
        for (int i = 0; i < _worldList.Count; i++)
        {
            ids[i] = _worldList[i].WorldId;
        }

        _worldIds = ids;
        _tradeRouter = new WorldDirectoryTradeRouter(this);
        _smeltingRouter = new WorldDirectorySmeltingRouter(this);
        _storageRouter = new WorldDirectoryStorageRouter(this);
        _playerTradeRouter = new WorldDirectoryPlayerTradeRouter(this);
        _duelRouter = new WorldDirectoryDuelRouter(this);
        _bountyRouter = new WorldDirectoryBountyRouter(this);
    }

    /// <summary>
    /// Applies developer-only overrides to the world they target (<see cref="WorldDebugOverrides.EntryWorldId"/>, else the
    /// starter default) and makes every character enter that world. Call once at boot, before players connect.
    /// </summary>
    /// <param name="overrides">The overrides read from the host configuration.</param>
    /// <returns>A one-line description of what was applied, for the boot log.</returns>
    /// <exception cref="ArgumentException">The world id is unknown, or the world rejects the overrides.</exception>
    public string ApplyDebugOverrides(WorldDebugOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        string worldId = overrides.EntryWorldId ?? _defaultWorldId;
        if (!_worlds.TryGetValue(worldId, out AuthoritativeWorld? target))
        {
            throw new ArgumentException($"Unknown debug spawn world '{worldId}'.", nameof(overrides));
        }

        _debugEntryWorldId = target.WorldId;
        // Rift rooms are not where players enter, so this override goes to the rift world whatever the target is.
        _riftWorld?.DebugRiftClearRooms = overrides.RiftClearRooms;

        return $"world={target.WorldId}, {target.ApplyDebugOverrides(overrides)}";
    }

    /// <summary>Gets the starter default world instance (typically <c>"skyhaven"</c>).</summary>
    public AuthoritativeWorld DefaultWorld => _worlds[_defaultWorldId];

    private IPlayerPresenceObserver? _presence;

    /// <summary>Gets or sets who hears players entering and leaving the world (the chat roster, ADR-058).</summary>
    public IPlayerPresenceObserver? Presence
    {
        get => _presence;
        set
        {
            _presence = value;
            for (int i = 0; i < _worldList.Count; i++)
            {
                _worldList[i].Presence = value;
            }
        }
    }

    /// <summary>
    /// Gets or sets the chat system-line API (ADR-058 D9); every world uses it to mirror trade requests in chat (ADR-059).
    /// </summary>
    public Carbon.Abstractions.Chat.ISystemNoticeService? Notices
    {
        get => _worldList.Count > 0 ? _worldList[0].Notices : null;
        set
        {
            for (int i = 0; i < _worldList.Count; i++)
            {
                _worldList[i].Notices = value;
            }
        }
    }

    /// <summary>Gets or sets the domain lifecycle observer attached to every hosted world (ADR-069).</summary>
    public IWorldLifecycleObserver? LifecycleObserver
    {
        get => _worldList.Count > 0 ? _worldList[0].LifecycleObserver : null;
        set
        {
            for (int i = 0; i < _worldList.Count; i++)
            {
                _worldList[i].LifecycleObserver = value;
            }
        }
    }

    /// <summary>All active world instances.</summary>
    public IReadOnlyList<AuthoritativeWorld> Worlds => _worldList;

    /// <summary>Looks up a world instance by identifier.</summary>
    internal bool TryGetWorld(string worldId, out AuthoritativeWorld? world) =>
        _worlds.TryGetValue(worldId, out world);

    /// <summary>Resolves the world currently hosting <paramref name="connectionId"/>, or <see cref="DefaultWorld"/>.</summary>
    public AuthoritativeWorld ResolveForConnection(ulong connectionId)
    {
        if (_connectionWorld.TryGetValue(connectionId, out string? worldId)
            && _worlds.TryGetValue(worldId, out AuthoritativeWorld? world))
        {
            return world;
        }

        return this.DefaultWorld;
    }

    /// <inheritdoc/>
    public ulong WorldSeed => this.DefaultWorld.WorldSeed;

    /// <inheritdoc/>
    public float TileSize => this.DefaultWorld.TileSize;

    /// <inheritdoc/>
    public float Frequency => this.DefaultWorld.Frequency;

    /// <inheritdoc/>
    public Vector2 DefaultSpawnWorldPosition => this.DefaultWorld.DefaultSpawnWorldPosition;

    /// <inheritdoc/>
    public ushort TickRate => this.DefaultWorld.TickRate;

    /// <inheritdoc/>
    public ulong CurrentTick => this.DefaultWorld.CurrentTick;

    /// <inheritdoc/>
    public IWorldTradeService Trade => _tradeRouter;

    /// <inheritdoc/>
    public IWorldSmeltingService Smelting => _smeltingRouter;

    /// <inheritdoc/>
    public IWorldStorageService Storage => _storageRouter;

    /// <inheritdoc/>
    public IWorldPlayerTradeService PlayerTrade => _playerTradeRouter;

    /// <inheritdoc/>
    public IWorldDuelService Duels => _duelRouter;

    /// <inheritdoc/>
    public IWorldBountyService Bounties => _bountyRouter;

    /// <summary>Initializes chunk deltas and build permissions across all worlds.</summary>
    public async Task InitializeAllFromStoreAsync(CancellationToken ct = default)
    {
        // The day counter starts again with each run (ADR-077), so the rows of an earlier run would come back when its day
        // numbers come round: none is kept.
        if (_sharedBounties is not null)
        {
            await _sharedBounties.Store.DeleteBeforeDayAsync(int.MaxValue, ct).ConfigureAwait(false);
        }

        // The table holds the rows of every world: it is read once and each world takes its own.
        IChunkDeltaStore? store = null;
        IReadOnlyList<ChunkDeltaRecord> rows = [];
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (!ReferenceEquals(store, _worldList[i].ChunkDeltaStore))
            {
                store = _worldList[i].ChunkDeltaStore;
                rows = await store.LoadAllAsync(ct).ConfigureAwait(false);
            }

            await _worldList[i].InitializeFromStoreAsync(rows, ct).ConfigureAwait(false);
        }
    }

    /// <summary>Applies a hot-reloaded <see cref="WorldCatalogSnapshot"/> across all worlds.</summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _sharedBounties?.UpdatePolicy(BountyBoardPolicy.FromCatalogs(_sharedCreatureCatalog, snapshot.Economy?.Items, _sharedSpawning));
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].ApplyGameData(snapshot);
        }
    }

    /// <summary>Applies hot-reloaded game data across all worlds.</summary>
    public void ApplyGameData(
        GameEconomy? economy,
        NeedsConfig needsConfig,
        FoodCatalog foodCatalog,
        ProgressionConfig? progression = null,
        StatusEffectCatalog? statusEffects = null,
        StaminaConfig? stamina = null,
        WaterRules? water = null,
        PropRegrowthRules? propRegrowth = null,
        RaceCatalog? races = null,
        PropHarvestTable? propHarvest = null,
        DefinitionRegistry<ushort, SkillDefinition>? skills = null)
    {
        _sharedBounties?.UpdatePolicy(BountyBoardPolicy.FromCatalogs(_sharedCreatureCatalog, economy?.Items, _sharedSpawning));
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].ApplyGameData(economy, needsConfig, foodCatalog, progression, statusEffects, stamina, water, propRegrowth, races, propHarvest, skills);
        }
    }

    /// <inheritdoc/>
    public long GetCharacterSaveStamp(Guid characterId) => _characterWrites.FinishedCount(characterId);

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null)
    {
        ArgumentNullException.ThrowIfNull(character);

        // Entering the world finishes a sign-in, and a stopping server takes no new ones.
        if (_shutdownDoors.IsClosed)
        {
            return new EnterWorldOutcome(OpStatus.Forbidden, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        }

        EnterWorldOutcome outcome;
        lock (_entry)
        {
            outcome = this.EnterNewestLocked(connectionId, ref character, look, saveStamp);
        }

        if (outcome.Status == OpStatus.Ok)
        {
            this.Presence?.OnPlayerEntered(connectionId, character.Id, character.Name, outcome.PlayerNetworkId, outcome.Power, outcome.ClassId);
        }

        return outcome;
    }

    // Ends every session of the character in any world, then enters with what the newest of them held. A conflict (a
    // commit holds the bag elsewhere, or a save finished after the row was read) asks the caller to read again.
    private EnterWorldOutcome EnterNewestLocked(
        ulong connectionId, ref CharacterRecord character, CharacterLook? look, long? saveStamp)
    {
        Guid characterId = character.Id;

        // Choosing another character in a fight quits this one like any other way of leaving (ADR-124 D5).
        if (_connectionWorld.TryGetValue(connectionId, out string? playingId)
            && _worlds.TryGetValue(playingId, out AuthoritativeWorld? playing)
            && playing.WouldLingerOnSwitch(connectionId, characterId))
        {
            _ = this.LeaveWorld(connectionId);
        }

        if (AuthoritativeWorld.ResumeOrRefuse(_worldList, connectionId, character, look, out AuthoritativeWorld? resumedIn) is { } resumedOrRefused)
        {
            if (resumedIn is not null)
            {
                this.BindToLocked(connectionId, resumedIn);
            }

            return resumedOrRefused;
        }

        CharacterRecord peek = this.TryGetPendingCharacterSnapshot(characterId, out CharacterRecord? live) ? live! : character;
        string peekTarget = this.EntryWorldOf(peek);
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsSaveHeld(characterId) && !string.Equals(_worldList[i].WorldId, peekTarget, StringComparison.OrdinalIgnoreCase))
            {
                return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
            }
        }

        CharacterRecord? newest = null;
        bool fromSession = false;
        for (int i = 0; i < _worldList.Count; i++)
        {
            bool ended = _worldList[i].EndSessionsOf(characterId);
            if (_worldList[i].TryGetPendingCharacterSnapshot(characterId, out CharacterRecord? pending) && pending is not null &&
                (ended || newest is null || (!fromSession && pending.UpdatedAtUtc > newest.UpdatedAtUtc)))
            {
                newest = pending;
                fromSession |= ended;
            }
        }

        if (newest is null && saveStamp is { } stamp && stamp != _characterWrites.FinishedCount(characterId))
        {
            return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        }

        character = newest ?? character;

        // ADR-097: nobody logs in onto the battlefield.
        character = this.LeaveEndedTowerRun(character);
        character = this.LeaveEndedRift(character);
        character = this.LeaveCavernsIfDead(character);
        string targetId = this.EntryWorldOf(character);

        if (_connectionWorld.TryGetValue(connectionId, out string? previousId)
            && !string.Equals(previousId, targetId, StringComparison.OrdinalIgnoreCase)
            && _worlds.TryGetValue(previousId, out AuthoritativeWorld? previousWorld))
        {
            _ = previousWorld.LeaveWorld(connectionId);
        }

        AuthoritativeWorld target = _worlds[targetId];
        EnterWorldOutcome outcome = target.Admit(connectionId, character, look, unsaved: newest is not null);
        if (outcome.Status != OpStatus.Ok)
        {
            return outcome;
        }

        _connectionWorld[connectionId] = target.WorldId;
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (!ReferenceEquals(_worldList[i], target))
            {
                _worldList[i].HandOn(characterId);
            }
        }

        return outcome;
    }

    // ADR-124 D6: the connection now plays in the world the lingering player stood in.
    private void BindToLocked(ulong connectionId, AuthoritativeWorld world)
    {
        if (_connectionWorld.TryGetValue(connectionId, out string? previousId)
            && !string.Equals(previousId, world.WorldId, StringComparison.OrdinalIgnoreCase)
            && _worlds.TryGetValue(previousId, out AuthoritativeWorld? previousWorld))
        {
            _ = previousWorld.LeaveWorld(connectionId);
        }

        _connectionWorld[connectionId] = world.WorldId;
    }

    /// <inheritdoc/>
    public void ExpelAccount(Guid accountId)
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].ExpelAccount(accountId);
        }
    }

    private string EntryWorldOf(CharacterRecord character) =>
        _debugEntryWorldId ?? (!string.IsNullOrWhiteSpace(character.WorldId) && _worlds.TryGetValue(character.WorldId, out AuthoritativeWorld? saved) && !saved.IsWarWorld
            ? saved.WorldId
            : _defaultWorldId);

    // ADR-031 D6, ADR-076 D5: who logged out dead in the caverns rises at the sanctuary, not at a cave down there.
    private CharacterRecord LeaveCavernsIfDead(CharacterRecord character) =>
        character.CurrentHealth <= 0f
        && !string.IsNullOrWhiteSpace(character.WorldId)
        && _worlds.TryGetValue(character.WorldId, out AuthoritativeWorld? saved)
        && string.Equals(saved.GeneratorKind, WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase)
            ? character with { WorldId = _defaultWorldId, HasReturnPosition = false }
            : character;

    /// <inheritdoc/>
    public byte GetZoneTier(float positionX, float positionY) => this.DefaultWorld.GetZoneTier(positionX, positionY);

    /// <inheritdoc/>
    public bool LeaveWorld(ulong connectionId)
    {
        this.Presence?.OnPlayerLeft(connectionId);
        if (_connectionWorld.TryRemove(connectionId, out string? worldId)
            && _worlds.TryGetValue(worldId, out AuthoritativeWorld? world))
        {
            return world.LeaveWorld(connectionId);
        }

        return false;
    }

    /// <inheritdoc/>
    public bool IsAccountOnline(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            return false;
        }

        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsAccountOnline(accountId))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public void RefreshPlayerVisibility(ulong connectionId) =>
        this.ResolveForConnection(connectionId).RefreshPlayerVisibility(connectionId);

    /// <inheritdoc/>
    public bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character)
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].TryGetPendingCharacterSnapshot(characterId, out character))
            {
                return true;
            }
        }

        character = null;
        return false;
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds;

    /// <inheritdoc/>
    public ulong GetWorldSeed(ulong connectionId = 0UL)
    {
        if (connectionId != 0UL &&
            _connectionWorld.TryGetValue(connectionId, out string? worldId) &&
            _worlds.TryGetValue(worldId, out AuthoritativeWorld? active))
        {
            return active.WorldSeed;
        }

        return _worlds.TryGetValue("overworld", out AuthoritativeWorld? overworld)
            ? overworld.WorldSeed
            : this.DefaultWorld.WorldSeed;
    }

    /// <inheritdoc/>
    public ValueTask<WorldAdminOutcome> SubmitAdminActionAsync(
        WorldAdminRequest request,
        string? worldId = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        AuthoritativeWorld target;
        if (!string.IsNullOrWhiteSpace(worldId))
        {
            if (!_worlds.TryGetValue(worldId.Trim(), out AuthoritativeWorld? explicitWorld))
            {
                return ValueTask.FromResult(WorldAdminOutcome.Failed(OpStatus.NotFound, worldId));
            }

            target = explicitWorld;
        }
        else if (request.TargetConnectionId != 0UL)
        {
            target = this.ResolveForConnection(request.TargetConnectionId);
        }
        else if (request.ActorConnectionId != 0UL)
        {
            target = this.ResolveForConnection(request.ActorConnectionId);
        }
        else
        {
            target = this.DefaultWorld;
        }

        return target.SubmitAdminActionAsync(request, worldId: null, ct);
    }

    /// <summary>Configures singleplayer cheat-lock and multiplayer RBAC policy across all hosted worlds (ADR-078).</summary>
    public void ConfigureAccessPolicy(
        bool singleplayerMode,
        GameMode singleplayerDefaultGameMode,
        Carbon.Abstractions.Permissions.ISingleplayerCheatsOverride? cheatsOverride,
        Carbon.Abstractions.Permissions.IConnectionRoleTracker? roleTracker)
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].ConfigureAccessPolicy(singleplayerMode, singleplayerDefaultGameMode, cheatsOverride, roleTracker);
        }
    }

    /// <inheritdoc/>
    public OpStatus EnforceSingleplayerGameModePolicy(bool allowCheats, GameMode defaultMode, GameMode? requestedMode = null)
    {
        OpStatus overall = OpStatus.Ok;
        for (int i = 0; i < _worldList.Count; i++)
        {
            OpStatus res = _worldList[i].EnforceSingleplayerGameModePolicy(allowCheats, defaultMode, requestedMode);
            if (res != OpStatus.Ok)
            {
                overall = res;
            }
        }

        return overall;
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitAdminWorldTransferAsync(
        ulong connectionId,
        string targetWorldId,
        Vector2? destinationWorldPosition = null,
        CancellationToken ct = default) =>
        ct.IsCancellationRequested
            ? ValueTask.FromCanceled<WorldTransferOutcome>(ct)
            : this.TransferPlayerAdminAsync(connectionId, targetWorldId, destinationWorldPosition, ct);

    /// <inheritdoc/>
    public WorldEnvironmentSnapshot GetEnvironmentSnapshot(string? worldId = null)
    {
        if (!string.IsNullOrWhiteSpace(worldId) && _worlds.TryGetValue(worldId.Trim(), out AuthoritativeWorld? explicitWorld))
        {
            return explicitWorld.GetEnvironmentSnapshot();
        }

        return this.DefaultWorld.GetEnvironmentSnapshot();
    }

    /// <inheritdoc/>
    public bool TryGetPlayerContext(ulong connectionId, out string worldId, out int playerLevel)
    {
        if (connectionId != 0UL)
        {
            AuthoritativeWorld resolved = this.ResolveForConnection(connectionId);
            if (resolved.TryGetPlayerContext(connectionId, out worldId, out playerLevel))
            {
                return true;
            }
        }

        worldId = this.DefaultWorld.WorldId;
        playerLevel = 1;
        return false;
    }

    private async ValueTask<WorldTransferOutcome> TransferPlayerAdminAsync(
        ulong connectionId,
        string targetWorldId,
        Vector2? destinationWorldPosition,
        CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return WorldTransferOutcome.Failed(OpStatus.Conflict);
        }

        WorldTransferOutcome outcome = await this.ExecuteWorldTransferAsync(
            connectionId,
            targetWorldId,
            requirePortalTile: null,
            destinationWorldPosition,
            notifyOutbound: true,
            ct,
            byOperator: true).ConfigureAwait(false);
        return outcome;
    }

    /// <inheritdoc/>
    public ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        ulong connectionId,
        Carbon.Contracts.Maps.WaystoneCommandKind kind,
        int tileX,
        int tileY,
        string name) =>
        _fastTravelRouter.ExecuteWaystoneCommandAsync(connectionId, kind, tileX, tileY, name);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitShrinePrayAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitShrinePrayAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(
        ulong connectionId,
        string targetWorldId,
        int portalTileX,
        int portalTileY)
    {
        ArgumentNullException.ThrowIfNull(targetWorldId);

        if (_fastTravelRouter.TryHandlePortalTarget(connectionId, targetWorldId, portalTileX, portalTileY, out ValueTask<WorldTransferOutcome> fastTravelOutcome))
        {
            return fastTravelOutcome;
        }

        return this.ExecuteWorldTransferAsync(
            connectionId,
            targetWorldId,
            requirePortalTile: (portalTileX, portalTileY),
            destinationWorldPosition: null,
            notifyOutbound: false,
            CancellationToken.None,
            refuseDead: true);
    }

    private async ValueTask<WorldTransferOutcome> ExecuteWorldTransferAsync(
        ulong connectionId,
        string targetWorldId,
        (int X, int Y)? requirePortalTile,
        Vector2? destinationWorldPosition,
        bool notifyOutbound,
        CancellationToken ct,
        bool war = false,
        uint warMatchId = 0U,
        bool intoTower = false,
        bool intoRift = false,
        bool byOperator = false,
        bool refuseDead = false)
    {
        if (string.IsNullOrWhiteSpace(targetWorldId) || !_worlds.TryGetValue(targetWorldId.Trim(), out AuthoritativeWorld? target))
        {
            return WorldTransferOutcome.Failed(OpStatus.NotFound);
        }

        AuthoritativeWorld source = this.ResolveForConnection(connectionId);
        // ADR-095: only the Tower Keeper leads into the tower, never a portal, a waystone or an admin move.
        if (target.IsTowerWorld && !intoTower)
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        // ADR-106: likewise only the Rift Keeper's offer leads into a rift.
        if (target.IsRiftWorld && !intoRift)
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        // ADR-097: only the guild war leads onto the battlefield and off it, never a portal, a recall or an admin move.
        if (!war && (source.IsWarWorld || target.IsWarWorld))
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        if (ReferenceEquals(source, target) && destinationWorldPosition is null)
        {
            return WorldTransferOutcome.Failed(OpStatus.Invalid);
        }

        bool isCaveTransition = source.WorldKind == WorldKind.Dungeon || target.WorldKind == WorldKind.Dungeon;
        Carbon.Maps.Caverns.CaveEntranceSite caveSite = default;
        if (requirePortalTile is { } portal)
        {
            OpStatus refusal = this.CheckPortal(connectionId, source, target, portal, isCaveTransition, out caveSite);
            if (refusal != OpStatus.Ok)
            {
                return WorldTransferOutcome.Failed(refusal);
            }
        }

        CharacterRecord nextRecord;
        CharacterRecord saved;
        EnterWorldOutcome entered;
        CharacterWrite write;
        lock (_entry)
        {
            if (!source.TrySnapshotAndLeaveForTransfer(connectionId, out CharacterRecord? snapshot, out float leaveX, out float leaveY, byOperator, refuseDead)
                || snapshot is null)
            {
                return WorldTransferOutcome.Failed(refuseDead && source.IsPlayerDead(connectionId) ? OpStatus.Forbidden : OpStatus.NotFound);
            }

            if (destinationWorldPosition is { } explicitPos)
            {
                nextRecord = snapshot with { WorldId = target.WorldId, PositionX = explicitPos.X, PositionY = explicitPos.Y };
            }
            else if (isCaveTransition && caveSite.Exists)
            {
                nextRecord = BuildCaveTransferRecord(source, target, snapshot, in caveSite);
            }
            else
            {
                nextRecord = BuildTransferRecord(source, target, snapshot, leaveX, leaveY);
            }

            // A war fighter's saved record stays the one from before the war (ADR-097 D5); they enter rested and clean.
            saved = nextRecord;
            if (target.IsWarWorld)
            {
                saved = snapshot;
                target.ExpectWarFighter(snapshot, warMatchId);
                nextRecord = nextRecord with { CurrentHealth = snapshot.MaxHealth, CurrentMana = snapshot.MaxMana, CurrentStamina = snapshot.MaxStamina, StatusEffects = string.Empty };
            }

            // Counted before the player can act in the target world, so a vault commit there waits for this save.
            _characterWrites.Begin(nextRecord.Id);
            write = new CharacterWrite(_characterWrites, nextRecord.Id);
            entered = target.TryEnterWorld(connectionId, nextRecord);
            if (entered.Status != OpStatus.Ok)
            {
                // Roll back eviction from source so a failed target entry never leaves the player stranded.
                _ = source.Admit(connectionId, snapshot, look: null, unsaved: true);
                write.Dispose();
                return WorldTransferOutcome.Failed(entered.Status);
            }

            _connectionWorld[connectionId] = target.WorldId;
        }

        using CharacterWrite inFlight = write;
        this.Presence?.OnPlayerEntered(connectionId, nextRecord.Id, nextRecord.Name, entered.PlayerNetworkId, entered.Power, entered.ClassId);
        try
        {
            await source.FlushTransferredPlayerAsync(saved, ct).ConfigureAwait(false);
        }
        catch
        {
            target.MarkPlayerDirtyForTransfer(connectionId);
            throw;
        }

        WorldTransferOutcome transfer = new(
            OpStatus.Ok,
            entered.WorldId,
            entered.WorldKind,
            entered.GeneratorKind,
            entered.WorldSeed,
            entered.TileSize,
            entered.Frequency,
            entered.PositionX,
            entered.PositionY,
            entered.PlayerNetworkId,
            entered.ServerTick);
        if (notifyOutbound)
        {
            target.OutboundSink.SendWorldZoneTransfer(connectionId, in transfer);
            target.OutboundSink.SendWorldEnvironment(connectionId, target.GetEnvironmentSnapshot());
            target.RefreshPlayerVisibility(connectionId);
        }

        return transfer;
    }

    // A packet names a tile and a target, both chosen by the client: the source world must hold a real exit at that tile,
    // within reach, that leads to that target.
    private OpStatus CheckPortal(
        ulong connectionId,
        AuthoritativeWorld source,
        AuthoritativeWorld target,
        (int X, int Y) tile,
        bool isCaveTransition,
        out Carbon.Maps.Caverns.CaveEntranceSite caveSite)
    {
        caveSite = default;
        if (isCaveTransition)
        {
            // A cave leads between the overworld and the caverns under it, and nowhere else.
            if (source.WorldKind != WorldKind.Overworld && target.WorldKind != WorldKind.Overworld)
            {
                return OpStatus.Invalid;
            }

            return !source.IsNearPortalTile(connectionId, tile.X, tile.Y) ? OpStatus.OutOfRange
                : source.TryResolveCavePortalAt(tile.X, tile.Y, out caveSite) ? OpStatus.Ok
                : OpStatus.NotFound;
        }

        if (!this.HasPortalTo(source.WorldId, target.WorldId))
        {
            return OpStatus.Invalid;
        }

        return source.TryValidateStructureAccess(connectionId, tile.X, tile.Y, StructureKind.AirshipBalloon, out _)
            ? OpStatus.Ok
            : OpStatus.OutOfRange;
    }

    private bool HasPortalTo(string sourceWorldId, string targetWorldId)
    {
        if (_portals.TryGetValue(sourceWorldId, out IReadOnlyList<WorldPortalLink>? links))
        {
            for (int i = 0; i < links.Count; i++)
            {
                if (string.Equals(links[i].TargetWorldId, targetWorldId, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) =>
        this.ResolveForConnection(connectionId).CollectNearbyPlayersAsync(connectionId, radius, output);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds) =>
        this.ResolveForConnection(connectionId).TryChargeDiamondsAsync(connectionId, diamonds);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) =>
        this.ResolveForConnection(connectionId).TryChargeGoldAsync(connectionId, gold);

    /// <inheritdoc/>
    public void EnqueueMoveInput(ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false) =>
        this.ResolveForConnection(connectionId).EnqueueMoveInput(connectionId, clientTick, direction, sprint, jump);

    /// <inheritdoc/>
    public OpStatus EnqueueAttackInput(ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot) =>
        this.ResolveForConnection(connectionId).EnqueueAttackInput(connectionId, targetNetworkId, aimWorldPosition, abilitySlot);

    /// <inheritdoc/>
    public OpStatus EnqueuePickupLoot(ulong connectionId, ulong lootNetworkId) =>
        this.ResolveForConnection(connectionId).EnqueuePickupLoot(connectionId, lootNetworkId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        this.ResolveForConnection(connectionId).SubmitAllocateCharacterPointAsync(connectionId, kind, targetId, amount);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSkillTrainingAsync(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation) =>
        this.ResolveForConnection(connectionId).SubmitSkillTrainingAsync(connectionId, npcNetworkId, skillId, operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId) =>
        this.ResolveForConnection(connectionId).SubmitEquipSkillAsync(connectionId, slotIndex, skillId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(ulong connectionId) =>
        this.ResolveForConnection(connectionId).SubmitCharacterRespecAsync(connectionId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSetRestingAsync(ulong connectionId, bool rest) =>
        this.ResolveForConnection(connectionId).SubmitSetRestingAsync(connectionId, rest);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPetCommandAsync(ulong connectionId, Carbon.Contracts.Entities.PetAction action, byte slot, byte bagSlot) =>
        this.ResolveForConnection(connectionId).SubmitPetCommandAsync(connectionId, action, slot, bagSlot);

    /// <inheritdoc/>
    public async ValueTask<WorldMutationOutcome> SubmitRespawnAsync(ulong connectionId, RespawnMode mode = RespawnMode.Sanctuary)
    {
        AuthoritativeWorld current = this.ResolveForConnection(connectionId);
        WorldMutationOutcome outcome = await current.SubmitRespawnAsync(connectionId, mode).ConfigureAwait(false);
        if (outcome.Status == OpStatus.Ok &&
            mode == RespawnMode.Sanctuary &&
            current.WorldKind == WorldKind.Dungeon &&
            !ReferenceEquals(current, this.DefaultWorld))
        {
            _ = await this.ExecuteWorldTransferAsync(
                connectionId,
                this.DefaultWorld.WorldId,
                requirePortalTile: null,
                destinationWorldPosition: this.DefaultWorld.DefaultSpawnWorldPosition,
                notifyOutbound: true,
                CancellationToken.None).ConfigureAwait(false);
        }

        return outcome;
    }

    /// <inheritdoc/>
    public bool TryGetInventorySnapshot(ulong connectionId, List<(ushort SlotIndex, ItemSlot Slot)> output) =>
        this.ResolveForConnection(connectionId).TryGetInventorySnapshot(connectionId, output);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFarmActionAsync(ulong connectionId, Carbon.Contracts.Maps.FarmActionKind action, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitFarmActionAsync(connectionId, action, tileX, tileY);

    /// <inheritdoc/>
    public bool TryPopulateFarmPlotSync(ulong connectionId, int chunkX, int chunkY, int start, Carbon.Contracts.Maps.S2C.FarmPlotSync packet) =>
        this.ResolveForConnection(connectionId).TryPopulateFarmPlotSync(connectionId, chunkX, chunkY, start, packet);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingCastAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitFishingCastAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitFishingReelAsync(ulong connectionId) =>
        this.ResolveForConnection(connectionId).SubmitFishingReelAsync(connectionId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestAcceptAsync(ulong connectionId) =>
        this.ResolveForConnection(connectionId).SubmitQuestAcceptAsync(connectionId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTurnInAsync(ulong connectionId, ulong npcNetworkId) =>
        this.ResolveForConnection(connectionId).SubmitQuestTurnInAsync(connectionId, npcNetworkId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestTrackAsync(ulong connectionId, bool tracked) =>
        this.ResolveForConnection(connectionId).SubmitQuestTrackAsync(connectionId, tracked);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitQuestSkipAsync(ulong connectionId) =>
        this.ResolveForConnection(connectionId).SubmitQuestSkipAsync(connectionId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonExchangeAsync(ulong connectionId, ulong keeperNetworkId, ushort itemId, ushort quantity) =>
        this.ResolveForConnection(connectionId).SubmitSeasonExchangeAsync(connectionId, keeperNetworkId, itemId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, Carbon.Contracts.Common.SeasonKind? season) =>
        this.ResolveForConnection(connectionId).SubmitSeasonSwitchAsync(connectionId, season);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitTreasureActionAsync(ulong connectionId, TreasureAction action) =>
        this.ResolveForConnection(connectionId).SubmitTreasureActionAsync(connectionId, action);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSelectHotbarSlotAsync(ulong connectionId, byte slotIndex) =>
        this.ResolveForConnection(connectionId).SubmitSelectHotbarSlotAsync(connectionId, slotIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCraftRecipeAsync(ulong connectionId, ushort recipeId, ushort quantity) =>
        this.ResolveForConnection(connectionId).SubmitCraftRecipeAsync(connectionId, recipeId, quantity);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitMoveInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort expectedItemId) =>
        this.ResolveForConnection(connectionId).SubmitMoveInventorySlotAsync(connectionId, fromSlot, toSlot, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSplitInventorySlotAsync(ulong connectionId, ushort fromSlot, ushort toSlot, ushort quantity, ushort expectedItemId) =>
        this.ResolveForConnection(connectionId).SubmitSplitInventorySlotAsync(connectionId, fromSlot, toSlot, quantity, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSortInventoryAsync(ulong connectionId) =>
        this.ResolveForConnection(connectionId).SubmitSortInventoryAsync(connectionId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDestroyInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        this.ResolveForConnection(connectionId).SubmitDestroyInventoryItemAsync(connectionId, slotIndex, quantity, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeSpawnItemAsync(ulong connectionId, ushort itemId, ushort quantity, ushort targetSlot, CreativeInventoryOp operation) =>
        this.ResolveForConnection(connectionId).SubmitCreativeSpawnItemAsync(connectionId, itemId, quantity, targetSlot, operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCreativeFlightAsync(ulong connectionId, bool isFlying) =>
        this.ResolveForConnection(connectionId).SubmitCreativeFlightAsync(connectionId, isFlying);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUpgradeInventoryItemAsync(ulong connectionId, ushort slotIndex, ushort protectionItemId = 0) =>
        this.ResolveForConnection(connectionId).SubmitUpgradeInventoryItemAsync(connectionId, slotIndex, protectionItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDropInventoryItemAsync(ulong connectionId, ushort slotIndex, int quantity, ushort expectedItemId) =>
        this.ResolveForConnection(connectionId).SubmitDropInventoryItemAsync(connectionId, slotIndex, quantity, expectedItemId);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, byte steps, RepairVenue venue) =>
        this.ResolveForConnection(connectionId).SubmitRepairItemAsync(connectionId, slotIndex, expectedItemId, steps, venue);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEnchantItemAsync(ulong connectionId, ushort slotIndex, ushort expectedItemId, EnchantAction action, ushort scrollItemId, byte lineIndex) =>
        this.ResolveForConnection(connectionId).SubmitEnchantItemAsync(connectionId, slotIndex, expectedItemId, action, scrollItemId, lineIndex);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSocketItemAsync(ulong connectionId, SocketAction action, ushort slotIndex, byte socketIndex, ushort gemSlotIndex) =>
        this.ResolveForConnection(connectionId).SubmitSocketItemAsync(connectionId, action, slotIndex, socketIndex, gemSlotIndex);

    /// <inheritdoc/>
    public ValueTask<LuckyWheelSpinReceipt> SubmitLuckyWheelSpinAsync(ulong connectionId, ulong npcNetworkId, byte spinCount) =>
        this.ResolveForConnection(connectionId).SubmitLuckyWheelSpinAsync(connectionId, npcNetworkId, spinCount);

    /// <inheritdoc/>
    public bool TryPopulateChunkDeltaPacket(ulong connectionId, int chunkX, int chunkY, uint knownRevision, MapChunkDelta target, bool isEndOfStream = true, ChunkDeltaColumns? columns = null) =>
        this.ResolveForConnection(connectionId).TryPopulateChunkDeltaPacket(connectionId, chunkX, chunkY, knownRevision, target, isEndOfStream, columns);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitHarvestPropAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitHarvestPropAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureAsync(ulong connectionId, int tileX, int tileY, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        this.ResolveForConnection(connectionId).SubmitPlaceStructureAsync(connectionId, tileX, tileY, structureType, rotation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitPlaceStructureBatchAsync(ulong connectionId, (int X, int Y)[] tiles, StructureKind structureType, StructureRotation rotation = StructureRotation.North) =>
        this.ResolveForConnection(connectionId).SubmitPlaceStructureBatchAsync(connectionId, tiles, structureType, rotation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitDemolishStructureAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitDemolishStructureAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitRepairStructureAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitRepairStructureAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitUninstallStructureAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitUninstallStructureAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleDoorAsync(ulong connectionId, int tileX, int tileY) =>
        this.ResolveForConnection(connectionId).SubmitToggleDoorAsync(connectionId, tileX, tileY);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitToggleNoRoofAsync(ulong connectionId, int tileX, int tileY, bool noRoof) =>
        this.ResolveForConnection(connectionId).SubmitToggleNoRoofAsync(connectionId, tileX, tileY, noRoof);

    /// <inheritdoc/>
    public async ValueTask<WorldMutationOutcome> SubmitBuildPermissionUpdateAsync(ulong connectionId, string targetCharacterName, bool allow)
    {
        AuthoritativeWorld current = this.ResolveForConnection(connectionId);
        WorldMutationOutcome outcome = await current.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow).ConfigureAwait(false);
        if (outcome.Status == OpStatus.NotFound)
        {
            outcome = new WorldMutationOutcome(this.ShareWithAbsent(current, connectionId, targetCharacterName, allow), 0);
        }

        // The rights are the server's: the plots of another world follow them too (ADR-125 D2).
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].RefreshSprinklers(outcome.Status);
        }

        return outcome;
    }

    // The rights are the server's, so the friend may be in another world. Each world's lock is taken on its own.
    private OpStatus ShareWithAbsent(AuthoritativeWorld current, ulong connectionId, string name, bool allow)
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].TryFindCharacter(name, out Guid guest))
            {
                return current.TryShareWithCharacter(connectionId, guest, allow);
            }
        }

        return OpStatus.NotFound;
    }

    /// <inheritdoc/>
    public void StepFixedTick()
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].StepFixedTick();
        }

        this.StepParties();
        this.StepRiftOffers();
    }

    /// <inheritdoc/>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) =>
        // The periodic flush, the save command and the last flush of a shutdown never run side by side.
        _flushes.RunAsync(this.FlushObservedAsync, ct);

    /// <summary>Gets the doors a stopping server closes.</summary>
    internal ShutdownDoors Doors => _shutdownDoors;

    /// <summary>Gets or sets who is told how every save of the worlds ended.</summary>
    public IFlushObserver? FlushObserver { get; set; }

    /// <summary>Gets how many character saves are queued and not yet written, over every world.</summary>
    public int PendingSaveCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _worldList.Count; i++)
            {
                count += _worldList[i].PendingSaveCount;
            }

            return count;
        }
    }

    private async Task FlushObservedAsync(CancellationToken ct)
    {
        long started = Stopwatch.GetTimestamp();
        try
        {
            await this.FlushWorldsAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            this.FlushObserver?.FlushCompleted(Stopwatch.GetElapsedTime(started), succeeded: false);
            throw;
        }

        this.FlushObserver?.FlushCompleted(Stopwatch.GetElapsedTime(started), succeeded: true);
    }

    private async Task FlushWorldsAsync(CancellationToken ct)
    {
        // A world that owes a character its save goes first: the world holding them writes the newer record after it, in the
        // same flush. A failed world does not keep the others from saving.
        List<AuthoritativeWorld> order = _worldList.FindAll(static world => world.OwesCharacterSaves);
        order.AddRange(_worldList.FindAll(world => !order.Contains(world)));

        List<Exception>? failures = null;
        for (int i = 0; i < order.Count; i++)
        {
            try
            {
                await order[i].FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                (failures ??= []).Add(ex);
            }
        }

        if (failures is not null)
        {
            ct.ThrowIfCancellationRequested();
            if (failures.Count == 1)
            {
                ExceptionDispatchInfo.Capture(failures[0]).Throw();
            }

            throw new AggregateException("Several worlds were not saved.", failures);
        }

        if (_achievements is { } achievements)
        {
            await achievements.FlushAsync(ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public UnsavedWorldRows CountUnsaved()
    {
        // A character owed by one world may be held by another: counted once.
        HashSet<Guid> characters = [];
        int chunks = 0;
        for (int i = 0; i < _worldList.Count; i++)
        {
            chunks += _worldList[i].AddUnsaved(characters);
        }

        return new UnsavedWorldRows(characters.Count, chunks);
    }

    /// <inheritdoc/>
    public void FailPendingCommands()
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].FailPendingCommands();
        }
    }

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout)
    {
        bool allStopped = true;
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (!_worldList[i].StopBackgroundBuilds(timeout))
            {
                allStopped = false;
            }
        }

        return allStopped;
    }

    private static CharacterRecord BuildCaveTransferRecord(
        AuthoritativeWorld source,
        AuthoritativeWorld target,
        CharacterRecord snapshot,
        in Carbon.Maps.Caverns.CaveEntranceSite site)
    {
        if (target.WorldKind == WorldKind.Dungeon)
        {
            (float surfaceReturnX, float surfaceReturnY) = site.GetSurfaceReturnPosition(source.TileSize);
            (float cavernEntryX, float cavernEntryY) = site.GetUndergroundLandingPosition(target.TileSize);
            return snapshot with
            {
                WorldId = target.WorldId,
                PositionX = cavernEntryX,
                PositionY = cavernEntryY,
                ReturnWorldId = source.WorldId,
                ReturnPositionX = surfaceReturnX,
                ReturnPositionY = surfaceReturnY,
                HasReturnPosition = true,
            };
        }

        (float surfaceExitX, float surfaceExitY) = site.GetSurfaceReturnPosition(target.TileSize);
        return snapshot with
        {
            WorldId = target.WorldId,
            PositionX = surfaceExitX,
            PositionY = surfaceExitY,
        };
    }

    private static CharacterRecord BuildTransferRecord(
        AuthoritativeWorld source,
        AuthoritativeWorld target,
        CharacterRecord snapshot,
        float leaveX,
        float leaveY)
    {
        if (target.WorldKind == WorldKind.Dungeon)
        {
            int fromTileX = (int)MathF.Floor(leaveX / MathF.Max(1f, source.TileSize));
            int fromTileY = (int)MathF.Floor(leaveY / MathF.Max(1f, source.TileSize));
            if (target.TryFindNearestCaveSite(fromTileX, fromTileY, out Carbon.Maps.Caverns.CaveEntranceSite nearestSite))
            {
                return BuildCaveTransferRecord(source, target, snapshot, in nearestSite);
            }
        }

        if (target.WorldKind == WorldKind.TownHub && source.WorldKind != WorldKind.TownHub)
        {
            Vector2 hubSpawn = target.DefaultSpawnWorldPosition;
            return snapshot with
            {
                WorldId = target.WorldId,
                PositionX = hubSpawn.X,
                PositionY = hubSpawn.Y,
                ReturnWorldId = source.WorldId,
                ReturnPositionX = leaveX,
                ReturnPositionY = leaveY,
                HasReturnPosition = true,
            };
        }

        if (target.WorldKind != WorldKind.TownHub
            && snapshot.HasReturnPosition
            && string.Equals(snapshot.ReturnWorldId, target.WorldId, StringComparison.OrdinalIgnoreCase))
        {
            return snapshot with
            {
                WorldId = target.WorldId,
                PositionX = snapshot.ReturnPositionX,
                PositionY = snapshot.ReturnPositionY,
            };
        }

        Vector2 destSpawn = target.DefaultSpawnWorldPosition;
        return snapshot with
        {
            WorldId = target.WorldId,
            PositionX = destSpawn.X,
            PositionY = destSpawn.Y,
        };
    }

    private readonly struct CharacterWrite(Persistence.CharacterWriteLedger writes, Guid characterId) : IDisposable
    {
        public void Dispose() => writes.End(characterId);
    }

    private sealed class WorldDirectoryTradeRouter(WorldDirectory directory) : IWorldTradeService
    {
        public ValueTask<WorldMutationOutcome> SubmitTraderOpenAsync(ulong connectionId, ulong traderNetworkId) =>
            directory.ResolveForConnection(connectionId).Trade.SubmitTraderOpenAsync(connectionId, traderNetworkId);

        public ValueTask<WorldMutationOutcome> SubmitTraderSellBatchAsync(ulong connectionId, ulong traderNetworkId, ushort[] slotIndices, ushort[] itemIds, ushort[] quantities, long expectedGold) =>
            directory.ResolveForConnection(connectionId).Trade.SubmitTraderSellBatchAsync(connectionId, traderNetworkId, slotIndices, itemIds, quantities, expectedGold);

        public ValueTask<WorldMutationOutcome> SubmitTraderBuyBatchAsync(ulong connectionId, ulong traderNetworkId, long epoch, byte[] stockSlots, ushort[] itemIds, ushort[] quantities, long expectedGold) =>
            directory.ResolveForConnection(connectionId).Trade.SubmitTraderBuyBatchAsync(connectionId, traderNetworkId, epoch, stockSlots, itemIds, quantities, expectedGold);
    }

    private sealed class WorldDirectorySmeltingRouter(WorldDirectory directory) : IWorldSmeltingService
    {
        public ValueTask<WorldMutationOutcome> SubmitFurnaceOpenAsync(ulong connectionId, int tileX, int tileY, bool open) =>
            directory.ResolveForConnection(connectionId).Smelting.SubmitFurnaceOpenAsync(connectionId, tileX, tileY, open);

        public ValueTask<WorldMutationOutcome> SubmitFurnaceTransferAsync(
            ulong connectionId,
            int tileX,
            int tileY,
            FurnaceSlot slot,
            bool take,
            ushort bagSlot,
            ushort quantity,
            ushort expectedItemId) =>
            directory.ResolveForConnection(connectionId).Smelting.SubmitFurnaceTransferAsync(connectionId, tileX, tileY, slot, take, bagSlot, quantity, expectedItemId);
    }

    private sealed class WorldDirectoryStorageRouter(WorldDirectory directory) : IWorldStorageService
    {
        public ValueTask<WorldMutationOutcome> SubmitQuickStackAsync(ulong connectionId, ulong excludedSlots) =>
            directory.ResolveForConnection(connectionId).Storage.SubmitQuickStackAsync(connectionId, excludedSlots);

        public ValueTask<WorldMutationOutcome> SubmitStorageWatchAsync(ulong connectionId, StorageWatchPurpose purpose) =>
            directory.ResolveForConnection(connectionId).Storage.SubmitStorageWatchAsync(connectionId, purpose);

        public ValueTask<WorldMutationOutcome> SubmitChestOpenAsync(ulong connectionId, int tileX, int tileY, bool open) =>
            directory.ResolveForConnection(connectionId).Storage.SubmitChestOpenAsync(connectionId, tileX, tileY, open);

        public ValueTask<WorldMutationOutcome> SubmitChestTransferAsync(
            ulong connectionId,
            int tileX,
            int tileY,
            byte chestSlot,
            bool take,
            ushort bagSlot,
            ushort quantity,
            ushort expectedItemId) =>
            directory.ResolveForConnection(connectionId).Storage.SubmitChestTransferAsync(connectionId, tileX, tileY, chestSlot, take, bagSlot, quantity, expectedItemId);
    }

    // A trade is between two players of one world: each request goes to the requester's world, which only finds the
    // other player there (ADR-059).
    private sealed class WorldDirectoryDuelRouter(WorldDirectory directory) : IWorldDuelService
    {
        public ValueTask<WorldMutationOutcome> SubmitDuelCommandAsync(ulong connectionId, Carbon.Contracts.Entities.DuelAction action, ulong targetNetworkId) =>
            directory.ResolveForConnection(connectionId).Duels.SubmitDuelCommandAsync(connectionId, action, targetNetworkId);
    }

    private sealed class WorldDirectoryPlayerTradeRouter(WorldDirectory directory) : IWorldPlayerTradeService
    {
        public ValueTask<WorldMutationOutcome> SubmitTradeRequestAsync(ulong connectionId, ulong targetNetworkId) =>
            directory.ResolveForConnection(connectionId).PlayerTrade.SubmitTradeRequestAsync(connectionId, targetNetworkId);

        public ValueTask<WorldMutationOutcome> SubmitTradeRespondAsync(ulong connectionId, ulong requesterNetworkId, bool accept) =>
            directory.ResolveForConnection(connectionId).PlayerTrade.SubmitTradeRespondAsync(connectionId, requesterNetworkId, accept);

        public ValueTask<WorldMutationOutcome> SubmitTradeOfferAsync(ulong connectionId, uint sessionId, long gold, ushort[] bagSlots, ushort[] itemIds, ushort[] quantities) =>
            directory.ResolveForConnection(connectionId).PlayerTrade.SubmitTradeOfferAsync(connectionId, sessionId, gold, bagSlots, itemIds, quantities);

        public ValueTask<WorldMutationOutcome> SubmitTradeCommandAsync(ulong connectionId, uint sessionId, PlayerTradeAction action, uint revision) =>
            directory.ResolveForConnection(connectionId).PlayerTrade.SubmitTradeCommandAsync(connectionId, sessionId, action, revision);
    }

    private sealed class WorldDirectoryBountyRouter(WorldDirectory directory) : IWorldBountyService
    {
        public ValueTask<WorldBountyOutcome> SubmitBountyActionAsync(
            ulong connectionId,
            BountyActionKind action,
            byte slotIndex,
            int tileX,
            int tileY,
            CancellationToken ct = default) =>
            directory.ResolveForConnection(connectionId).Bounties.SubmitBountyActionAsync(connectionId, action, slotIndex, tileX, tileY, ct);
    }
}

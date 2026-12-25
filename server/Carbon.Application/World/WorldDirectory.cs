// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Commerce;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.FastTravel;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Rift;
using Carbon.Application.World.Tower;
using Carbon.Application.World.War;
using Microsoft.Extensions.Logging;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Contracts.Maps.S2C;
using Carbon.Contracts.Social;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Networking;
using Carbon.Maps.Worlds;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World;

/// <summary>
/// Builds, ticks, saves and stops the concurrent <see cref="AuthoritativeWorld"/> instances (e.g. Skyhaven and Overworld)
/// and routes per-connection commands to them (ADR-050). Who plays where is <see cref="WorldSessions"/>, the moves
/// between worlds <see cref="WorldTransfers"/>.
/// </summary>
public sealed partial class WorldDirectory : IAuthoritativeWorld, IWorldGuildWarService, IWorldZoneTransferService, INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector, IAchievementService
{
    private readonly ShutdownDoors _shutdownDoors;
    private readonly WorldLoader _loader;
    private readonly WorldShutdown _shutdown;
    private readonly Dictionary<string, AuthoritativeWorld> _worlds;
    private readonly List<AuthoritativeWorld> _worldList;
    private readonly Dictionary<string, IReadOnlyList<WorldPortalLink>> _portals;
    private readonly WorldSessions _sessions;
    private readonly WorldTransfers _transfers;
    private readonly WorldDirectoryTradeRouter _tradeRouter;
    private readonly WorldDirectorySmeltingRouter _smeltingRouter;
    private readonly WorldDirectoryStorageRouter _storageRouter;
    private readonly WorldDirectoryPlayerTradeRouter _playerTradeRouter;
    private readonly WorldDirectoryDuelRouter _duelRouter;
    private readonly WorldDirectoryBountyRouter _bountyRouter;
    private readonly WorldFastTravelRouter _fastTravelRouter;
    private readonly Persistence.FlushTurns _flushes = new();
    private readonly WorldTickQueue _onTick = new();
    private readonly string _defaultWorldId;
    private AuthoritativeWorld? _towerWorld;
    private AuthoritativeWorld? _riftWorld;
    private RiftOfferService? _riftOffers;
    private TowerEntryService? _towerEntry;
    private AuthoritativeWorld? _warWorld;
    private readonly IReadOnlyList<string> _worldIds;
    private readonly ILogger? _logger;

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
            };
            if (firstDeps is not null)
            {
                deps = deps with { Shared = firstDeps.Shared };
            }

            allDeps[i] = deps;
            firstDeps ??= deps;
        }

        _defaultWorldId = catalog.StarterDefault.WorldId;
        this.Shared = firstDeps?.Shared ?? new SharedWorldState();

        AuthoritativeWorld?[] orderedWorlds = new AuthoritativeWorld?[catalog.All.Count];

        // The ground is built before the caverns under it, which take its cave entrances.
        for (int i = 0; i < catalog.All.Count; i++)
        {
            if (string.Equals(catalog.All[i].GeneratorKind, WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            AuthoritativeWorld world = new(allDeps[i]);
            orderedWorlds[i] = world;
            if (world.CaveResolver is { } resolver)
            {
                this.Shared.CaveEntrances.Offer(world.WorldSeed, world.Frequency, world.TileSize, resolver);
            }
        }

        for (int i = 0; i < catalog.All.Count; i++)
        {
            orderedWorlds[i] ??= new AuthoritativeWorld(allDeps[i]);
        }

        for (int i = 0; i < orderedWorlds.Length; i++)
        {
            AuthoritativeWorld world = orderedWorlds[i]!;
            _worlds[world.WorldId] = world;
            _worldList.Add(world);
        }

        _logger = firstDeps?.Logger;
        _shutdownDoors = firstDeps?.Doors ?? new ShutdownDoors();
        List<ArenaReturn> arenaReturns = [];
        _sessions = new WorldSessions(_worldList, _worlds, _defaultWorldId, this.Shared, _shutdownDoors, arenaReturns);
        _transfers = new WorldTransfers(_sessions, _worlds, _portals, this.Shared.CharacterWrites, _logger);
        this.AttachArenas(arenaReturns);
        this.AttachRiftOffers();
        this.AttachTowerEntry();
        _fastTravelRouter = new WorldFastTravelRouter(
            this.ResolveForConnection,
            () => this.DefaultWorld,
            _worldList,
            _worlds,
            _transfers);
        this.Shared.EveryWorld.Set(_sessions.NotifyEveryWorld);
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].StoredBests = this;
            _worldList[i].SetHomeRecallCallback(_fastTravelRouter.ExecuteHomeRecallAsync);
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
        _loader = new WorldLoader(_worldList, this.Shared.Bounties);
        _shutdown = new WorldShutdown(_worldList, _onTick);
    }

    // Both arena worlds send their players home, and take nobody back whose run is over.
    private void AttachArenas(List<ArenaReturn> ways)
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            AuthoritativeWorld world = _worldList[i];
            if (world.IsTowerWorld)
            {
                _towerWorld = world;
                this.AttachWayBack(world, WorldTransferPurpose.Tower, world.HasTowerRun, ways);
            }
            else if (world.IsRiftWorld)
            {
                _riftWorld = world;
                this.AttachWayBack(world, WorldTransferPurpose.Rift, world.HasRiftMember, ways);
            }
        }
    }

    private void AttachRiftOffers()
    {
        if (_riftWorld is { } rift)
        {
            _riftOffers = new RiftOfferService(
                _transfers, rift.Rifts, this.DefaultWorld.Rifts, rift.OutboundSink, () => this.Shared.Notices.OrNull,
                rift.WorldId, _defaultWorldId, rift.TileSize, this.TickRate, _shutdownDoors, this.Shared.PartyRoster, _logger);
        }
    }

    private void AttachTowerEntry()
    {
        if (_towerWorld is { } tower)
        {
            _towerEntry = new TowerEntryService(
                _transfers,
                this.ByWorldId(static world => true, static world => world.Towers),
                tower.WorldId,
                tower.TowerBests,
                _shutdownDoors);
        }
    }

    /// <summary>Starts guild wars (boot, after the guilds are loaded). Without a battlefield world there are none.</summary>
    public async Task OpenGuildWarsAsync(IGuildWarRoster roster, IGuildWarStore store)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(store);
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].IsWarWorld)
            {
                _warWorld = _worldList[i];
                WarRecruits recruits = new(
                    _transfers,
                    this.ByWorldId(IsLasting, static world => world.WarReadiness),
                    connectionId => this.ResolveForConnection(connectionId).IsInCreativeOrGodMode(connectionId),
                    _shutdownDoors);
                GuildWarMover mover = new(_transfers, recruits, _warWorld.Warfield, _warWorld.WorldId, _warWorld.TileSize);
                await _warWorld.OpenGuildWarsAsync(roster, store, recruits, mover).ConfigureAwait(false);
            }
        }
    }

    private static bool IsLasting(AuthoritativeWorld world) =>
        string.Equals(world.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(world.GeneratorKind, "procedural", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(world.GeneratorKind, WorldGeneratorFactory.CavernKind, StringComparison.OrdinalIgnoreCase);

    private Dictionary<string, TService> ByWorldId<TService>(Predicate<AuthoritativeWorld> takes, Func<AuthoritativeWorld, TService> service)
    {
        Dictionary<string, TService> services = new(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < _worldList.Count; i++)
        {
            if (takes(_worldList[i]))
            {
                services.Add(_worldList[i].WorldId, service(_worldList[i]));
            }
        }

        return services;
    }

    private void AttachWayBack(AuthoritativeWorld arena, WorldTransferPurpose purpose, Func<Guid, bool> hasPlace, List<ArenaReturn> ways)
    {
        ArenaReturn back = new(
            _transfers, arena.WorldId, _defaultWorldId, this.DefaultWorld.DefaultSpawnWorldPosition, purpose, hasPlace);
        arena.SetTowerReturnCallback(back.ReturnAsync);
        ways.Add(back);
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

        _sessions.DebugEntryWorldId = target.WorldId;
        // Rift rooms are not where players enter, so this override goes to the rift world whatever the target is.
        _riftWorld?.DebugRiftClearRooms = overrides.RiftClearRooms;

        return $"world={target.WorldId}, {target.ApplyDebugOverrides(overrides)}";
    }

    /// <summary>Gets the starter default world instance (typically <c>"skyhaven"</c>).</summary>
    public AuthoritativeWorld DefaultWorld => _worlds[_defaultWorldId];

    /// <summary>Gets what the worlds share; the host fills its slots at boot.</summary>
    public SharedWorldState Shared { get; }

    /// <summary>All active world instances.</summary>
    public IReadOnlyList<AuthoritativeWorld> Worlds => _worldList;

    /// <summary>Looks up a world instance by identifier.</summary>
    internal bool TryGetWorld(string worldId, out AuthoritativeWorld? world) =>
        _worlds.TryGetValue(worldId, out world);

    /// <summary>Resolves the world currently hosting <paramref name="connectionId"/>, or <see cref="DefaultWorld"/>.</summary>
    public AuthoritativeWorld ResolveForConnection(ulong connectionId) => _sessions.WorldOf(connectionId);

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

    /// <summary>Loads what every world starts with from the store.</summary>
    public Task InitializeAllFromStoreAsync(CancellationToken ct = default) => _loader.LoadAsync(ct);

    /// <summary>Applies a hot-reloaded <see cref="WorldCatalogSnapshot"/> across all worlds.</summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        this.Shared.Bounties?.ApplyGameData(snapshot);
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].ApplyGameData(snapshot);
        }
    }

    /// <inheritdoc/>
    public long GetCharacterSaveStamp(Guid characterId) => this.Shared.CharacterWrites.FinishedCount(characterId);

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null) =>
        _sessions.TryEnter(connectionId, character, look, saveStamp);

    /// <inheritdoc/>
    public void ExpelAccount(Guid accountId) => _sessions.Expel(accountId);

    /// <inheritdoc/>
    public byte GetZoneTier(float positionX, float positionY) => this.DefaultWorld.GetZoneTier(positionX, positionY);

    /// <inheritdoc/>
    public bool LeaveWorld(ulong connectionId) => _sessions.Leave(connectionId);

    /// <inheritdoc/>
    public bool IsAccountOnline(Guid accountId) => _sessions.IsAccountOnline(accountId);

    /// <inheritdoc/>
    public void RefreshPlayerVisibility(ulong connectionId) =>
        this.ResolveForConnection(connectionId).RefreshPlayerVisibility(connectionId);

    /// <inheritdoc/>
    public bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character) =>
        _sessions.TryGetPendingSnapshot(characterId, out character);

    /// <inheritdoc/>
    public IReadOnlyList<string> WorldIds => _worldIds;

    /// <inheritdoc/>
    public ulong GetWorldSeed(ulong connectionId = 0UL)
    {
        if (connectionId != 0UL && _sessions.TryGetWorldOf(connectionId, out AuthoritativeWorld? active))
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
            : _transfers.TravelAsync(
                new WorldJourney(connectionId, targetWorldId, WorldTransferPurpose.Operator) { Destination = destinationWorldPosition },
                ct);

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

        return _transfers.TravelAsync(
            new WorldJourney(connectionId, targetWorldId, WorldTransferPurpose.Portal) { PortalTile = (portalTileX, portalTileY) },
            CancellationToken.None);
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
            _ = await _transfers.TravelAsync(
                new WorldJourney(connectionId, this.DefaultWorld.WorldId, WorldTransferPurpose.Recall)
                {
                    Destination = this.DefaultWorld.DefaultSpawnWorldPosition,
                }).ConfigureAwait(false);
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
    public ValueTask<RiftStatusSnapshot> SubmitRiftCommandAsync(ulong connectionId, RiftAction action, ulong npcNetworkId, byte tier) =>
        _riftOffers?.SubmitAsync(connectionId, action, npcNetworkId, tier)
            ?? ValueTask.FromResult(RiftStatusSnapshot.Refused(OpStatus.NotFound, RiftError.Unavailable));

    /// <inheritdoc/>
    public ValueTask<TowerStatusSnapshot> SubmitTowerCommandAsync(ulong connectionId, TowerAction action, ulong npcNetworkId, byte floor) =>
        _towerEntry?.SubmitAsync(connectionId, action, npcNetworkId, floor)
            ?? ValueTask.FromResult(TowerStatusSnapshot.Refused(OpStatus.NotFound, TowerError.Unavailable));

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitGuildWarCommandAsync(ulong connectionId, GuildWarAction action, string targetTag) =>
        _warWorld?.War is { } war
            ? war.Inbox.SubmitAsync(connectionId, action, targetTag)
            : ValueTask.FromResult(new WorldMutationOutcome(OpStatus.NotFound, 0));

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
        ArgumentNullException.ThrowIfNull(targetCharacterName);
        AuthoritativeWorld current = this.ResolveForConnection(connectionId);
        WorldMutationOutcome outcome = this.TryFindElsewhere(current, targetCharacterName, out Guid guest)
            ? new WorldMutationOutcome(await _onTick.RunAsync(() => current.TryShareWithCharacter(connectionId, guest, allow)).ConfigureAwait(false), 0)
            : await current.SubmitBuildPermissionUpdateAsync(connectionId, targetCharacterName, allow).ConfigureAwait(false);

        // The rights are the server's: the plots of another world follow them too (ADR-125 D2).
        if (outcome.Status == OpStatus.Ok)
        {
            _ = _onTick.RunAsync(() => this.RefreshEverySprinkler(current));
        }

        return outcome;
    }

    // The rights are the server's, so the friend may be in another world. Each world's lock is taken on its own.
    private bool TryFindElsewhere(AuthoritativeWorld current, string name, out Guid characterId)
    {
        characterId = Guid.Empty;
        if (current.TryFindCharacter(name, out _))
        {
            return false;
        }

        for (int i = 0; i < _worldList.Count; i++)
        {
            if (_worldList[i].TryFindCharacter(name, out characterId))
            {
                return true;
            }
        }

        return false;
    }

    // The world that made the change has refreshed its own. Nobody waits for this, so a failure is logged here.
    private OpStatus RefreshEverySprinkler(AuthoritativeWorld changed)
    {
        try
        {
            for (int i = 0; i < _worldList.Count; i++)
            {
                if (!ReferenceEquals(_worldList[i], changed))
                {
                    _worldList[i].RefreshSprinklers(OpStatus.Ok);
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger?.LogError(ex, "Refreshing sprinklers after a change of build rights failed.");
            return OpStatus.Conflict;
        }

        return OpStatus.Ok;
    }

    /// <inheritdoc/>
    public void StepFixedTick()
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].StepFixedTick();
        }

        _sessions.StepParties(this.TickRate);
        _riftOffers?.Step();
        _onTick.Drain();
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

        // Achievements are counted apart from the worlds: a world that fails does not lose them.
        if (this.Shared.AchievementStorage.OrNull is { } achievements)
        {
            try
            {
                await achievements.FlushAsync(ct).ConfigureAwait(false);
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

            throw new AggregateException("Not everything was saved.", failures);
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
    public void FailPendingCommands() => _shutdown.FailPendingCommands();

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout) => _shutdown.StopBackgroundBuilds(timeout);

    /// <inheritdoc/>
    public void Handle(ulong connectionId, AchievementAction action, string titleId) =>
        this.Shared.Achievements.OrNull?.Handle(connectionId, action, titleId);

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

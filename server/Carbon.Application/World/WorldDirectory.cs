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
using Carbon.Contracts.Social;
using Carbon.Maps.Generators;
using Carbon.Maps.Worlds;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Abstractions.World.Admin;

namespace Carbon.Application.World;

/// <summary>
/// Builds, ticks, saves and stops the concurrent <see cref="AuthoritativeWorld"/> instances (e.g. Skyhaven and Overworld)
/// and routes per-connection commands to them (ADR-050). Who plays where is <see cref="WorldSessions"/>, the moves
/// between worlds <see cref="WorldTransfers"/>.
/// </summary>
public sealed partial class WorldDirectory : IWorldSessionGateway, IWorldVisibilityService, IWorldAdminService, IWorldSimulationLoop, IWorldZoneTransferService, INearbyPlayerQuery, IDiamondFeeCollector, IGoldFeeCollector, IAchievementService
{
    private readonly ShutdownDoors _shutdownDoors;
    private readonly WorldLoader _loader;
    private readonly WorldShutdown _shutdown;
    private readonly Dictionary<string, AuthoritativeWorld> _worlds;
    private readonly List<AuthoritativeWorld> _worldList;
    private readonly Dictionary<string, IReadOnlyList<WorldPortalLink>> _portals;
    private readonly WorldSessions _sessions;
    private readonly Parties.PartyPulse _partyPulse;
    private readonly WorldTransfers _transfers;
    private readonly WorldFastTravelRouter _fastTravelRouter;
    private readonly Persistence.FlushTurns _flushes = new();
    private readonly WorldTickQueue _onTick = new();
    private readonly string _defaultWorldId;
    private AuthoritativeWorld? _towerWorld;
    private AuthoritativeWorld? _riftWorld;
    private RiftOfferService? _riftOffers;
    private RiftOfferSteps? _riftOfferSteps;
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
        this.Shared = firstDeps?.Shared ?? throw new ArgumentException("A directory needs at least one world.", nameof(catalog));

        AuthoritativeWorld?[] orderedWorlds = new AuthoritativeWorld?[catalog.All.Count];

        // The ground is built before the caverns under it, which take its cave entrances.
        for (int i = 0; i < catalog.All.Count; i++)
        {
            if (Hosting.WorldTraits.GrowsCaverns(catalog.All[i].GeneratorKind))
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
        _partyPulse = new Parties.PartyPulse(this.Shared.PartyHeartbeat, _sessions.TryReadPartyVitals);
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
            _worldList[i].Features.QuestBest.Source = this;
            _worldList[i].Features.FastTravel.SetHomeRecallCallback(_fastTravelRouter.ExecuteHomeRecallAsync);
        }
        string[] ids = new string[_worldList.Count];
        for (int i = 0; i < _worldList.Count; i++)
        {
            ids[i] = _worldList[i].WorldId;
        }

        _worldIds = ids;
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
                this.AttachWayBack(world, WorldTransferPurpose.Tower, world.Features.TowerAdmission!.HasTowerRun, ways);
            }
            else if (world.IsRiftWorld)
            {
                _riftWorld = world;
                this.AttachWayBack(world, WorldTransferPurpose.Rift, world.Features.RiftAdmission!.HasRiftMember, ways);
            }
        }
    }

    private void AttachRiftOffers()
    {
        if (_riftWorld is { } rift)
        {
            RiftOffers offers = new();
            RiftAttendance attendance = new(_transfers, this.DefaultWorld.Features.RiftDesk, _defaultWorldId, this.Shared.PartyRoster);
            RiftTelling telling = new(rift.Features.Sinks.Rifts, this.Shared.Notices, rift.Features.RiftLedger, rift.Features.RiftDraw!.Time, rift.Features.RiftTicks!);
            RiftSetOut setOut = new(
                offers, attendance, rift.Features.RiftAdmission!, new ArenaEntry(_transfers, rift.WorldId, WorldTransferPurpose.Rift, _logger), telling, _logger);
            RiftProgressLoads loads = new(rift.Features.RiftLedger, _logger);
            RiftOpening opening = new(
                attendance, offers, rift.Features.RiftAdmission!, rift.Features.RiftLedger, loads, rift.Features.RiftDraw!, telling);
            RiftReplies replies = new(offers, attendance, rift.Features.RiftLedger, telling, setOut, rift.Features.RiftTicks!);
            _riftOffers = new RiftOfferService(
                attendance, rift.Features.RiftAdmission!, this.DefaultWorld.Features.RiftDesk, _shutdownDoors, loads, opening, replies);
            _riftOfferSteps = new RiftOfferSteps(offers, attendance, telling, setOut, _shutdownDoors, rift.Features.RiftTicks!);
        }
    }

    private void AttachTowerEntry()
    {
        if (_towerWorld is { } tower)
        {
            _towerEntry = new TowerEntryService(
                _transfers,
                new ArenaEntry(_transfers, tower.WorldId, WorldTransferPurpose.Tower, _logger),
                this.ByWorldId(static world => true, static world => world.Features.TowerKeeper),
                tower.WorldId,
                tower.Features.TowerAdmission!,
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
                    this.ByWorldId(IsLasting, static world => world.Features.WarReadiness),
                    connectionId => this.ResolveForConnection(connectionId).IsInCreativeOrGodMode(connectionId),
                    _shutdownDoors);
                GuildWarMover mover = new(_transfers, recruits, _warWorld.Features.Warfield, _warWorld.WorldId, _warWorld.TileSize);
                await _warWorld.Features.Warfield.OpenGuildWarsAsync(roster, store, recruits, mover).ConfigureAwait(false);
            }
        }
    }

    private static bool IsLasting(AuthoritativeWorld world) =>
        string.Equals(world.GeneratorKind, WorldGeneratorFactory.SkyhavenKind, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(world.GeneratorKind, "procedural", StringComparison.OrdinalIgnoreCase) ||
        world.IsCavern;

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
        arena.Features.Arenas.SetReturnCallback(back.ReturnAsync);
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
        _riftWorld?.Features.RiftWaves!.DebugClearRooms = overrides.RiftClearRooms;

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
    public ValueTask<bool> CollectNearbyPlayersAsync(ulong connectionId, float radius, List<ulong> output) =>
        this.ResolveForConnection(connectionId).CollectNearbyPlayersAsync(connectionId, radius, output);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeDiamondsAsync(ulong connectionId, long diamonds) =>
        this.ResolveForConnection(connectionId).TryChargeDiamondsAsync(connectionId, diamonds);

    /// <inheritdoc/>
    public ValueTask<bool> TryChargeGoldAsync(ulong connectionId, long gold) =>
        this.ResolveForConnection(connectionId).TryChargeGoldAsync(connectionId, gold);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSeasonSwitchAsync(ulong connectionId, Carbon.Contracts.Common.SeasonKind? season) =>
        this.ResolveForConnection(connectionId).SubmitSeasonSwitchAsync(connectionId, season);

    /// <inheritdoc/>
    public void StepFixedTick()
    {
        for (int i = 0; i < _worldList.Count; i++)
        {
            _worldList[i].StepFixedTick();
        }

        _partyPulse.Step(this.TickRate);
        _riftOfferSteps?.Step();
        _onTick.Drain();
    }

    /// <inheritdoc/>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) =>
        // The periodic flush, the save command and the last flush of a shutdown never run side by side.
        _flushes.RunAsync(this.FlushObservedAsync, ct);

    /// <summary>Gets who plays in which world, for the ports of the worlds.</summary>
    internal WorldSessions Sessions => _sessions;

    /// <summary>Gets what players ask of the party rift.</summary>
    internal Rift.RiftRequests RiftRequests => new(_riftOffers);

    /// <summary>Gets what players ask of portals and waystones, which lead from world to world.</summary>
    internal IWorldTravelService Travel => _fastTravelRouter;

    /// <summary>Gets what players ask about build rights, which are the server's.</summary>
    internal SharedBuildRights BuildRights => new(
        connectionId => _sessions.WorldOf(connectionId).Features.BuildRightsRequests,
        this.BuildRightsOfEveryWorld(),
        _onTick,
        _logger);

    /// <summary>Gets what guilds ask of the war.</summary>
    internal War.GuildWarDesk GuildWarDesk => new(() => _warWorld?.Features.Warfield.War);

    /// <summary>Gets what players ask about their own bodies, in whichever world they are.</summary>
    internal DungeonRecall SurvivalRequests => new(
        this.SurvivalPlaceOf, _transfers, _defaultWorldId, this.DefaultWorld.DefaultSpawnWorldPosition);

    private Construction.BuildRightsRequests[] BuildRightsOfEveryWorld()
    {
        Construction.BuildRightsRequests[] every = new Construction.BuildRightsRequests[_worldList.Count];
        for (int i = 0; i < every.Length; i++)
        {
            every[i] = _worldList[i].Features.BuildRightsRequests;
        }

        return every;
    }

    private SurvivalPlace SurvivalPlaceOf(ulong connectionId)
    {
        AuthoritativeWorld world = _sessions.WorldOf(connectionId);
        return new SurvivalPlace(world.Features.SurvivalRequests, world.WorldId, world.WorldKind == WorldKind.Dungeon);
    }

    /// <summary>Gets what players ask of the challenge tower.</summary>
    internal Tower.TowerRequests TowerRequests => new(_towerEntry);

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
}

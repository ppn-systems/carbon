// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Abstractions.World.Players;
using Carbon.Abstractions.World.Travel;
using Carbon.Application.Data.Stores.Social;
using Carbon.Application.World.Arenas;
using Carbon.Application.World.Core;
using Carbon.Application.World.Hosting;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;
using Carbon.Maps.Worlds;

namespace Carbon.Application.World;

/// <summary>
/// Holds the concurrent <see cref="AuthoritativeWorld"/> instances (e.g. Skyhaven and Overworld) and ticks them
/// (ADR-050). Who plays where is <see cref="WorldSessions"/>, the moves between worlds <see cref="WorldTransfers"/>, the
/// save of all of them <see cref="WorldSaveRounds"/>, what an operator asks <see cref="WorldOperatorDesk"/>.
/// </summary>
public sealed class WorldDirectory : IWorldSessionGateway, IWorldVisibilityService, IWorldSimulationLoop, IWorldSpectators
{
    private readonly WorldSet _set;
    private readonly WorldLoader _loader;
    private readonly WorldShutdown _shutdown;
    private readonly WorldSessions _sessions;
    private readonly Parties.PartyPulse _partyPulse;
    private readonly WorldTransfers _transfers;
    private readonly WorldArenas _arenas;
    private readonly NightPassing _nights;
    private readonly WorldFastTravelRouter _fastTravelRouter;
    private readonly WorldTickQueue _onTick = new();

    /// <summary>Initializes a new <see cref="WorldDirectory"/> from a catalog and per-template dependency builder.</summary>
    public WorldDirectory(
        WorldTemplateCatalog catalog,
        Func<WorldTemplate, AuthoritativeWorldDependencies> dependencyFactory)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(dependencyFactory);

        _set = WorldSet.Build(catalog, template => dependencyFactory(template) with { Journeys = template.Journeys });
        List<ArenaReturn> arenaReturns = [];
        _sessions = new WorldSessions(_set.All, _set.ById, _set.DefaultWorldId, this.Shared, _set.Doors, arenaReturns);
        _partyPulse = new Parties.PartyPulse(this.Shared.PartyHeartbeat, _sessions.TryReadPartyVitals);
        _transfers = new WorldTransfers(_sessions, _set.ById, _set.Passages, this.Shared.CharacterWrites, _set.Logger);
        _arenas = new WorldArenas(_set, _sessions, _transfers, arenaReturns);
        _fastTravelRouter = new WorldFastTravelRouter(
            this.ResolveForConnection,
            () => this.DefaultWorld,
            _set.All,
            _set.ById,
            _transfers);
        this.Shared.EveryWorld.Set(_sessions.NotifyEveryWorld);
        _nights = NightPassing.Over(
            _set.All, () => Math.Max(_set.Shared.ConnectionWorlds.Count - _set.Shared.Spectators.Count, this.CountHeldByPause(ownerLooksOn: false)));
        for (int i = 0; i < _set.All.Count; i++)
        {
            _set.All[i].Features.QuestBest.Source = _arenas;
            _set.All[i].Features.JourneyDepartures.SetCallback(_fastTravelRouter.DepartAsync);
        }

        _loader = new WorldLoader(_set.All, this.Shared.Bounties);
        _shutdown = new WorldShutdown(_set.All, _onTick);
        this.Saves = new WorldSaveRounds(_set.All, this.Shared);
        this.Operator = new WorldOperatorDesk(_set.All, this.DefaultWorld, _sessions, _transfers);
    }

    /// <summary>Starts guild wars (boot, after the guilds are loaded). Without a battlefield world there are none.</summary>
    public Task OpenGuildWarsAsync(IGuildWarRoster roster, GuildWarStore store)
    {
        ArgumentNullException.ThrowIfNull(roster);
        ArgumentNullException.ThrowIfNull(store);
        return _arenas.OpenGuildWarsAsync(roster, store);
    }

    /// <summary>Gets the save of all worlds.</summary>
    public WorldSaveRounds Saves { get; }

    /// <summary>Gets what an operator asks of the worlds.</summary>
    public WorldOperatorDesk Operator { get; }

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
        string worldId = overrides.EntryWorldId ?? _set.DefaultWorldId;
        if (!_set.ById.TryGetValue(worldId, out AuthoritativeWorld? target))
        {
            throw new ArgumentException($"Unknown debug spawn world '{worldId}'.", nameof(overrides));
        }

        _sessions.DebugEntryWorldId = target.WorldId;
        // Rift rooms are not where players enter, so this override goes to the rift world whatever the target is.
        _arenas.DebugRiftClearRooms = overrides.RiftClearRooms;

        return $"world={target.WorldId}, {target.ApplyDebugOverrides(overrides)}";
    }

    /// <summary>Gets the starter default world instance (typically <c>"skyhaven"</c>).</summary>
    public AuthoritativeWorld DefaultWorld => _set.Default;

    /// <summary>Gets what the worlds share; the host fills its slots at boot.</summary>
    public SharedWorldState Shared => _set.Shared;

    /// <summary>Gets how many players the worlds hold, those lingering after a lost connection included.</summary>
    public int PlayerCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < _set.All.Count; i++)
            {
                count += _set.All[i].PlayerCount;
            }

            return count;
        }
    }

    /// <summary>Whether the connection only looks on: its character's one life ended (ADR-202 D11).</summary>
    public bool IsSpectator(ulong connectionId) => this.Shared.Spectators.Contains(connectionId);

    /// <summary>
    /// How many a pause would hold up: the living, and the owner too when they only look on at others who live. One who
    /// looks on holds nothing up (ADR-202 D11).
    /// </summary>
    /// <param name="ownerLooksOn">Whether the one who asks for the pause only looks on.</param>
    public int CountHeldByPause(bool ownerLooksOn)
    {
        int living = 0;
        for (int i = 0; i < _set.All.Count; i++)
        {
            living += _set.All[i].LivingCount;
        }

        return living > 0 && ownerLooksOn ? living + 1 : living;
    }

    /// <summary>All active world instances.</summary>
    public IReadOnlyList<AuthoritativeWorld> Worlds => _set.All;

    /// <summary>Looks up a world instance by identifier.</summary>
    internal bool TryGetWorld(string worldId, out AuthoritativeWorld? world) =>
        _set.ById.TryGetValue(worldId, out world);

    /// <summary>Resolves the world currently hosting <paramref name="connectionId"/>, or <see cref="DefaultWorld"/>.</summary>
    public AuthoritativeWorld ResolveForConnection(ulong connectionId) => _sessions.WorldOf(connectionId);

    /// <summary>Gets the lock a move between worlds is made under.</summary>
    internal Lock SessionGate => _sessions.Gate;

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
        for (int i = 0; i < _set.All.Count; i++)
        {
            _set.All[i].ApplyGameData(snapshot);
        }
    }

    /// <inheritdoc/>
    public long GetCharacterSaveStamp(Guid characterId) => this.Shared.CharacterWrites.FinishedCount(characterId);

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null) =>
        _sessions.TryEnter(connectionId, character, look, saveStamp);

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
    public void StepFixedTick()
    {
        for (int i = 0; i < _set.All.Count; i++)
        {
            _set.All[i].StepFixedTick();
        }

        _partyPulse.Step(this.TickRate);
        _arenas.Step();
        _nights.Step();
        _onTick.Drain();
    }

    /// <inheritdoc/>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => this.Saves.FlushAsync(ct);

    /// <inheritdoc/>
    public UnsavedWorldRows CountUnsaved() => this.Saves.CountUnsaved();

    /// <summary>Gets who plays in which world, for the ports of the worlds.</summary>
    internal WorldSessions Sessions => _sessions;

    /// <summary>Gets the world half of an auction step.</summary>
    internal IPreparedStepWorld<AuctionTicket> AuctionSteps => new PreparedSteps<AuctionTicket>(
        connectionId => _sessions.WorldOf(connectionId).Features.Auction);

    /// <summary>Gets the world half of a mail step.</summary>
    internal IPreparedStepWorld<MailTicket> MailSteps => new PreparedSteps<MailTicket>(
        connectionId => _sessions.WorldOf(connectionId).Features.Mail);

    /// <summary>Gets the world half of a guild vault operation.</summary>
    internal IPreparedStepWorld<GuildVaultTicket> VaultSteps => new PreparedSteps<GuildVaultTicket>(
        connectionId => _sessions.WorldOf(connectionId).Features.GuildVault);

    /// <summary>Gets what the chat and the guilds ask of the world a sender is in.</summary>
    internal WorldChat.SendersChat SendersChat => new(connectionId => _sessions.WorldOf(connectionId).Features.Chat);

    /// <summary>Gets what players ask of the party rift.</summary>
    internal Rift.RiftRequests RiftRequests => _arenas.Rift;

    /// <summary>Gets what players ask of portals and waystones, which lead from world to world.</summary>
    internal IWorldTravelService Travel => _fastTravelRouter;

    /// <summary>Gets what players ask about build rights, which are the server's.</summary>
    internal SharedBuildRights BuildRights => new(
        connectionId => _sessions.WorldOf(connectionId).Features.BuildRightsRequests,
        this.BuildRightsOfEveryWorld(),
        _onTick,
        _set.Logger);

    /// <summary>Gets what guilds ask of the war.</summary>
    internal War.GuildWarDesk GuildWarDesk => _arenas.GuildWar;

    /// <summary>Gets what players ask about their own bodies, in whichever world they are.</summary>
    internal DungeonRecall SurvivalRequests => new(
        this.SurvivalPlaceOf, _transfers, _set.DefaultWorldId, this.DefaultWorld.DefaultSpawnWorldPosition);

    private Construction.Permissions.BuildRightsRequests[] BuildRightsOfEveryWorld()
    {
        Construction.Permissions.BuildRightsRequests[] every = new Construction.Permissions.BuildRightsRequests[_set.All.Count];
        for (int i = 0; i < every.Length; i++)
        {
            every[i] = _set.All[i].Features.BuildRightsRequests;
        }

        return every;
    }

    private SurvivalPlace SurvivalPlaceOf(ulong connectionId)
    {
        AuthoritativeWorld world = _sessions.WorldOf(connectionId);
        return new SurvivalPlace(world.Features.SurvivalRequests, world.WorldId, world.WorldKind == WorldKind.Dungeon);
    }

    /// <summary>Gets what players ask of the challenge tower.</summary>
    internal Tower.TowerRequests TowerRequests => _arenas.Tower;

    /// <summary>Gets the doors a stopping server closes.</summary>
    internal ShutdownDoors Doors => _set.Doors;

    /// <inheritdoc/>
    public void FailPendingCommands() => _shutdown.FailPendingCommands();

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout) => _shutdown.StopBackgroundBuilds(timeout);
}

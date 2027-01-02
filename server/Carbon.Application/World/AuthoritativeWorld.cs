// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence.Identity;
using Carbon.Abstractions.Persistence.World;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Lifecycle;
using Carbon.Application.Data.Stores.World;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.Core;
using Carbon.Application.World.Core.Combat;
using Carbon.Application.World.Hosting;
using Carbon.Application.World.Hosting.Composition;
using Carbon.Application.World.Monsters;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Players.Joining;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Storage;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;
using Carbon.Creatures;
using Carbon.Items.Catalog;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Maps.Topography;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Simulation.World;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;

namespace Carbon.Application.World;

/// <summary>
/// Thread-safe authoritative world simulation coordinator bridging fixed-tick ECS physics,
/// AI monsters/NPCs, melee &amp; skill combat, inventory/crafting persistence, procedural chunk deltas,
/// Spatial AoI replication, and zero-allocation tick dispatches.
/// </summary>
public sealed class AuthoritativeWorld
{
    /// <summary>
    /// Chunks around its own chunk a player may request, on each axis (audit SA-10): the stream radius plus one chunk of
    /// slack for the client's predicted position and requests in flight across a chunk boundary or a teleport.
    /// </summary>
    internal const int ChunkRequestReach = WorldDefaults.StreamChunkRadius + 1;

    private readonly Lock _gate = new();

    private readonly Hosting.WorldFeatures _parts;

    private readonly Hosting.WorldTickOrder _tick;

    /// <summary>
    /// Initializes a new instance of the <see cref="AuthoritativeWorld"/> class from a bundled dependencies object.
    /// </summary>
    /// <param name="dependencies">Configuration, persistence stores, and runtime collaborators for the world.</param>
    public AuthoritativeWorld(AuthoritativeWorldDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(dependencies);
        ArgumentNullException.ThrowIfNull(dependencies.ChunkDeltaStore);
        ArgumentNullException.ThrowIfNull(dependencies.CharacterStore);
        ArgumentNullException.ThrowIfNull(dependencies.Sinks);

        this.WorldId = dependencies.WorldId;
        this.WorldSeed = dependencies.WorldSeed;
        this.TileSize = dependencies.TileSize;
        this.Frequency = dependencies.Frequency;
        this.TickRate = dependencies.TickRate;
        _parts = WorldComposition.Compose(dependencies, _gate);
        _tick = new Hosting.WorldTickOrder(_parts);
    }

    /// <summary>Gets who takes characters into this world.</summary>
    internal PlayerAdmissionService Admission => _parts.Admission;

    /// <summary>Gets the world zone identifier (ADR-050).</summary>
    public string WorldId { get; }

    /// <summary>Gets the ruleset classification of this world zone (ADR-050).</summary>
    public WorldKind WorldKind => _parts.Traits.Kind;

    /// <summary>Gets the terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _parts.Traits.GeneratorKind;

    /// <summary>
    /// Switches the running server domains to tables rebuilt from a new config snapshot (ADR-014 hot reload, ADR-069).
    /// Runs under the world lock between ticks, so a tick sees either the old or the new tables, never a mix.
    /// </summary>
    public void ApplyGameData(WorldCatalogSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.NeedsConfig);
        ArgumentNullException.ThrowIfNull(snapshot.FoodCatalog);
        lock (_gate)
        {
            _parts.Reload.ApplyLocked(snapshot);
        }
    }

    /// <summary>Gets the playable races the server validates looks against (ADR-042).</summary>
    public RaceCatalog Races
    {
        get
        {
            lock (_gate)
            {
                return _parts.Tables.Races;
            }
        }
    }

    /// <summary>Gets the prop regrowth rules the simulation currently runs on (ADR-040).</summary>
    internal PropRegrowthRules PropRegrowth
    {
        get
        {
            lock (_gate)
            {
                return _parts.Tables.PropRegrowth;
            }
        }
    }

    /// <summary>Gets what chests hold, for tests that seed and inspect chests.</summary>
    internal ChestContents ChestContents => _parts.ChestContents;

    internal Task WaitForCodexHydrationAsync() => _parts.CodexLoader.WaitForPendingHydrationsAsync();

    /// <summary>Gets the status effect definitions the simulation currently runs on (ADR-029; immutable, swapped atomically).</summary>
    internal StatusEffectCatalog StatusEffects => _parts.StatusEffects.Catalog;

    /// <summary>Gets the progression tuning the simulation currently runs on (an immutable snapshot, swapped atomically).</summary>
    public ProgressionConfig Progression => _parts.DerivedStats.Config;

    /// <summary>Gets the item stat and recipe rules the simulation currently runs on.</summary>
    public ItemRules ItemRules
    {
        get
        {
            lock (_gate)
            {
                return _parts.Tables.ItemRules;
            }
        }
    }

    /// <summary>Gets the stamina tuning the simulation currently runs on (ADR-033).</summary>
    internal StaminaConfig StaminaConfig
    {
        get
        {
            lock (_gate)
            {
                return _parts.Stamina.Config;
            }
        }
    }

    /// <summary>Gets the needs tuning the simulation currently runs on.</summary>
    internal NeedsConfig NeedsConfig
    {
        get
        {
            lock (_gate)
            {
                return _parts.Needs.Config;
            }
        }
    }

    /// <summary>Gets the food catalog the simulation currently runs on.</summary>
    internal FoodCatalog FoodCatalog
    {
        get
        {
            lock (_gate)
            {
                return _parts.Needs.Food;
            }
        }
    }

    /// <summary>Gets the world generation seed.</summary>
    public ulong WorldSeed { get; }

    /// <summary>Gets the world generator version.</summary>
    public static ushort GeneratorVersion => ProceduralWorldGenerator.GeneratorVersion;

    /// <summary>Gets the world generator (tests: villages are planned with the served <c>structures.json</c>).</summary>
    internal IWorldGenerator Generator => _parts.Generator;

    /// <summary>Gets the world's cave entrance resolver when present (shared across overworld and matching cavern zones).</summary>
    internal Carbon.Maps.Landmarks.CaveEntranceResolver? CaveResolver => _parts.Generator.Caves;

    /// <summary>Gets the simulation, for tests that drive entities directly (kill and respawn guards).</summary>
    internal WorldSimulation Simulation => _parts.Simulation;

    /// <summary>Test seam: the creature systems, to start a monster attack directly.</summary>
    internal CreatureSystems Creatures => _parts.Creatures;

    /// <summary>Gets the outposts players have come near; <see langword="null"/> in a world without them.</summary>
    internal Outposts.OutpostGarrisons? Outposts => _parts.Outposts;

    /// <summary>Gets the watch over the wrecks and temples; <see langword="null"/> where there is no open sea.</summary>
    internal SeaPlaces.SeaWatches? SeaWatches => _parts.SeaWatches;

    /// <summary>Gets the streamed chunk world (tests read chunk deltas through it).</summary>
    internal ChunkWorld2D Chunks => _parts.ChunkWorld;

    /// <summary>Test seam: the furnaces (ADR-053).</summary>
    internal BurningFurnaces BurningFurnaces => _parts.BurningFurnaces;

    internal FurnaceWatchers FurnaceWatchers => _parts.FurnaceWatchers;

    internal FurnaceHand FurnaceHand => _parts.FurnaceHand;

    internal FurnaceRebuild FurnaceRebuild => _parts.FurnaceRebuild;

    internal FurnaceRound FurnaceRound => _parts.FurnaceRound;

    /// <summary>Test seam: player-to-player trade (ADR-059).</summary>
    internal PlayerTradeService PlayerTrades => _parts.PlayerTrade;

    /// <summary>Gets the requests and running trades (test seam).</summary>
    internal PlayerTradeTable TradeTable => _parts.TradeTable;

    /// <summary>Gets the invitations and running duels (test seam).</summary>
    internal Duels.DuelTable DuelTable => _parts.DuelTable;

    /// <summary>Test seam: the wandering trader (ADR-089).</summary>
    internal WanderingTraderService Wanderer => _parts.Wanderer;

    internal ProjectileService Projectiles => _parts.Projectiles;

    internal StatusEffectService StatusRules => _parts.StatusEffects;

    /// <summary>Gets what this world shares with the others of its server.</summary>
    public Hosting.SharedWorldState Shared => _parts.Shared;

    /// <summary>Test seam: the players in this world.</summary>
    internal PlayerRegistry Players => _parts.Players;

    /// <summary>Test seam: death and respawn (ADR-031).</summary>
    internal Death.PlayerDeath Death => _parts.Death;

    /// <summary>Test seam: what monsters forget when a player falls.</summary>
    internal MonsterAggro Aggro => _parts.Aggro;

    /// <summary>Gets the tile size in world units.</summary>
    public float TileSize { get; }

    /// <summary>Gets the macro terrain noise frequency.</summary>
    public float Frequency { get; }

    /// <summary>Gets the fixed simulation tick rate in Hertz.</summary>
    public ushort TickRate { get; }

    /// <summary>Gets the current authoritative server tick.</summary>
    public ulong CurrentTick
    {
        get
        {
            lock (_gate)
            {
                return _parts.Clock.CurrentTick;
            }
        }
    }

    internal bool IsLockHeldByCurrentThread => _gate.IsHeldByCurrentThread;

    /// <summary>Test seam: whether the connected player has an attack queued for the next tick.</summary>
    internal bool HasPendingAttackForConnection(ulong connectionId)
    {
        lock (_gate)
        {
            return _parts.Players.TryGetByConnection(connectionId, out PlayerState? state) && state.HasPendingAttack;
        }
    }

    /// <summary>Gets how many players are in this world.</summary>
    public int PlayerCount
    {
        get
        {
            lock (_gate)
            {
                return _parts.Players.Count;
            }
        }
    }

    /// <summary>Gets how many characters of the world are not only looking on.</summary>
    internal int LivingCount
    {
        get
        {
            lock (_gate)
            {
                return _parts.Players.Values.Count;
            }
        }
    }

    /// <summary>Gets the default safe starter spawn position.</summary>
    public Vector2 DefaultSpawnWorldPosition => _parts.ChunkWorld.SpawnWorldPosition;

    /// <summary>The store this world's chunk rows come from.</summary>
    internal Carbon.Application.Data.Stores.World.ChunkDeltaStore ChunkDeltaStore => _parts.ChunkDeltaStore;

    /// <summary>Gets where the build and door rights are kept, where they are kept at all.</summary>
    internal BuildPermissionStore? BuildPermissionStore => _parts.BuildPermissionStore;

    /// <summary>Gets the finished parts, for the ports of this world.</summary>
    internal Hosting.WorldFeatures Features => _parts;

    /// <summary>Hydrates persisted chunk deltas and trader state from storage into the world before accepting players.</summary>
    public async Task InitializeFromStoreAsync(CancellationToken ct = default)
    {
        await _parts.KeptClock.RestoreAsync(ct).ConfigureAwait(false);
        await _parts.StoreHydration.InitializeAsync(ct).ConfigureAwait(false);
    }

    /// <summary>The same, from chunk rows already read, which several worlds share.</summary>
    internal async Task InitializeFromStoreAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct)
    {
        await _parts.KeptClock.RestoreAsync(ct).ConfigureAwait(false);
        await _parts.StoreHydration.InitializeAsync(deltas, ct).ConfigureAwait(false);
    }

    /// <summary>Computes the progression zone tier at the given world-unit coordinates.</summary>
    public byte GetZoneTier(float positionX, float positionY) =>
        ZoneProgression.GetZoneTier(
            this.WorldSeed,
            TileSpace.TileOf(positionX, this.TileSize),
            TileSpace.TileOf(positionY, this.TileSize));

    /// <summary>Gets the doors a stopping server closes.</summary>
    internal ShutdownDoors Doors => _parts.ShutdownDoors;

    /// <summary>Test seam: the order of this world's tick.</summary>
    internal Hosting.WorldTickOrder TickOrder => _tick;

    /// <summary>Advances the simulation by one fixed tick and sends what each player sees.</summary>
    public void StepFixedTick()
    {
        lock (_gate)
        {
            _tick.RunLocked();
        }

        _tick.RunUnlocked();
    }

    /// <summary>Gets a mark to take before reading a character's row.</summary>
    public long GetCharacterSaveStamp(Guid characterId) => _parts.CharacterWrites.FinishedCount(characterId);

    /// <summary>Puts the character into this world and binds it to the connection (the entry rule of ADR-124 D6).</summary>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null)
    {
        ArgumentNullException.ThrowIfNull(character);
        return ResumeOrRefuse([this], connectionId, character, look, out _)
            ?? _parts.Admission.Admit(connectionId, character, look, unsaved: false);
    }

    /// <summary>
    /// The entry rule of ADR-124 D6, for one world and for all of them: a lingering character is taken over, another
    /// character of its account is refused with <see cref="OpStatus.Conflict"/>, and <see langword="null"/> says to
    /// enter as usual.
    /// </summary>
    internal static EnterWorldOutcome? ResumeOrRefuse(
        IReadOnlyList<AuthoritativeWorld> worlds,
        ulong connectionId,
        CharacterRecord character,
        CharacterLook? look,
        out AuthoritativeWorld? resumedIn)
    {
        for (int i = 0; i < worlds.Count; i++)
        {
            if (worlds[i]._parts.Resume.TryResume(connectionId, character.Id, look) is { } resumed)
            {
                resumedIn = worlds[i];
                return resumed;
            }
        }

        resumedIn = null;
        for (int i = 0; i < worlds.Count; i++)
        {
            lock (worlds[i]._gate)
            {
                if (worlds[i]._parts.Linger.HoldsAnother(character.AccountId, character.Id))
                {
                    return new EnterWorldOutcome(OpStatus.Conflict, 0, 0, 0, 0, 0, 0, 0, 0, 0);
                }
            }
        }

        return null;
    }

    /// <summary>Gets whether the connection's player plays another character and would linger if they left now.</summary>
    internal bool WouldLingerOnSwitch(ulong connectionId, Guid characterId)
    {
        lock (_gate)
        {
            return _parts.Players.TryGetByConnection(connectionId, out PlayerState? state) &&
                state.SourceCharacter.Id != characterId && _parts.Linger.WouldStay(state);
        }
    }

    /// <summary>The account was kicked or banned (ADR-124 D8).</summary>
    public void ExpelAccount(Guid accountId)
    {
        lock (_gate)
        {
            _parts.Linger.ExpelLocked(accountId);
        }
    }

    /// <summary>
    /// Ends every session of the character in this world and returns their connections. Its state stays pending here.
    /// </summary>
    internal List<ulong> EndSessionsOf(Guid characterId)
    {
        lock (_gate)
        {
            List<ulong> connections = [];
            foreach (KeyValuePair<ulong, PlayerState> pair in _parts.Players)
            {
                if (pair.Value.SourceCharacter.Id == characterId)
                {
                    connections.Add(pair.Key);
                }
            }

            foreach (ulong connectionId in connections)
            {
                _ = _parts.Departure.RemoveLocked(connectionId);
            }

            return connections;
        }
    }

    /// <summary>Gets whether a commit holds the character's saves here.</summary>
    internal bool IsSaveHeld(Guid characterId)
    {
        lock (_gate)
        {
            return _parts.SaveHolds.IsHeld(characterId);
        }
    }

    /// <summary>The character's newest state now lives in another world: this one stops writing it.</summary>
    internal void HandOn(Guid characterId)
    {
        lock (_gate)
        {
            if (_parts.Record.TryGetPendingLocked(_parts.Players.Everyone.Values, characterId, out CharacterRecord? pending))
            {
                _parts.Record.HandOnLocked(characterId, pending);
            }
        }
    }

    /// <summary>Removes the player of the connection; one in combat stays for a while first (ADR-124 D5).</summary>
    public bool LeaveWorld(ulong connectionId)
    {
        lock (_gate)
        {
            return _parts.Linger.TryStayLocked(connectionId) || _parts.Departure.RemoveLocked(connectionId);
        }
    }

    /// <summary>Whether any player of the account is in this world (ADR-075).</summary>
    public bool IsAccountOnline(Guid accountId)
    {
        if (accountId == Guid.Empty)
        {
            return false;
        }

        lock (_gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> kvp in _parts.Players)
            {
                // A lingering player is not online: the account signs in again and takes it over (ADR-124 D6).
                if (kvp.Value.SourceCharacter.AccountId == accountId && !kvp.Value.IsLingering)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Resolves the active session bound to a transport connection.</summary>
    internal bool TryGetSessionByConnection(ulong connectionId, out ConnectedPlayerSession? session)
    {
        lock (_gate)
        {
            if (_parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                session = state.Session;
                return true;
            }

            session = null;
            return false;
        }
    }

    /// <summary>Makes every entity in view spawn again for the connection on the next tick.</summary>
    public void RefreshPlayerVisibility(ulong connectionId)
    {
        lock (_gate)
        {
            // The client knows the world now: what belongs to the visit is told after that (ADR-138).
            if (_parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _parts.Replication.Track(connectionId);
                if (!state.KnowsWorld)
                {
                    state.KnowsWorld = true;
                    _parts.SeasonNews.ShowLocked(state);
                    _parts.RunningHunts.ShowLocked(state);
                    if (state.IsSpectator)
                    {
                        _parts.DeathNotice.RemindLocked(state);
                    }
                }
            }
        }
    }

    /// <summary>Gets the newest record of a character that no save has written yet.</summary>
    public bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character)
    {
        lock (_gate)
        {
            return _parts.SaveQueue.TryGetPending(_parts.Players.Everyone.Values, characterId, out character);
        }
    }

    /// <summary>Captures a fresh character snapshot, removes the player from this world, and reports their departure coordinates (ADR-050).</summary>
    public bool TrySnapshotAndLeaveForTransfer(
        ulong connectionId,
        out CharacterRecord? snapshot,
        out float leaveX,
        out float leaveY,
        bool cancelDuel = false,
        bool refuseDead = false)
    {
        lock (_gate)
        {
            bool left = _parts.TransferExit.TryLeaveLocked(connectionId, out snapshot, out Vector2 position, cancelDuel, refuseDead);
            leaveX = position.X;
            leaveY = position.Y;
            return left;
        }
    }

    /// <summary>Flags the player bound to <paramref name="connectionId"/> dirty so an immediate cross-world transfer flush persists their new zone (ADR-050, ADR-076).</summary>
    public void MarkPlayerDirtyForTransfer(ulong connectionId)
    {
        lock (_gate)
        {
            if (_parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _parts.Changes.MarkDirty(state, inventoryChanged: false);
            }
        }
    }

    /// <summary>
    /// Flushes only the transferred character record and any dirty bounty progress for that character (ADR-050, ADR-077),
    /// avoiding a full-world persistence flush on zone transitions.
    /// </summary>
    internal Task FlushTransferredPlayerAsync(CharacterRecord transferredRecord, CancellationToken ct = default) =>
        _parts.TransferredPlayerFlush.FlushAsync(transferredRecord, ct);

    /// <summary>Checks whether <paramref name="tileX"/>, <paramref name="tileY"/> is a valid cave portal in this world.</summary>
    public bool TryResolveCavePortalAt(int tileX, int tileY, out Carbon.Maps.Caverns.CaveEntranceSite site) =>
        _parts.CavePortals.TryResolvePortalAt(tileX, tileY, out site);

    /// <summary>Checks whether a shaft or an ascent stands at a tile of this world, and gives its mine's entrance.</summary>
    internal bool TryResolveDeepWayAt(int tileX, int tileY, out Carbon.Maps.Caverns.CaveEntranceSite site) =>
        _parts.CavePortals.TryResolveDeepWayAt(tileX, tileY, out site);

    /// <summary>Gets where one arrives in this world by the shaft or the ascent of a mine.</summary>
    internal bool TryGetDeepLanding(in Carbon.Maps.Caverns.CaveEntranceSite site, out System.Numerics.Vector2 position) =>
        _parts.CavePortals.TryGetDeepLanding(in site, out position);

    /// <summary>Counts that whoever is on this connection came down a shaft into this world; takes the world lock.</summary>
    internal void CountDescent(ulong connectionId)
    {
        lock (_gate)
        {
            if (_parts.Players.TryGetByConnection(connectionId, out PlayerState? state))
            {
                _parts.AchievementRecorder.OnAchievementDeedLocked(state, AchievementDeed.WentBelow);
            }
        }
    }

    /// <summary>The underworld: the land under the mines.</summary>
    internal bool IsDeep => _parts.Traits.IsDeep;

    /// <summary>Finds the nearest cave entrance/exit site in this world within 12 cells of <paramref name="fromTileX"/>, <paramref name="fromTileY"/>.</summary>
    internal bool TryFindNearestCaveSite(int fromTileX, int fromTileY, out Carbon.Maps.Caverns.CaveEntranceSite site) =>
        _parts.CavePortals.TryFindNearestSite(fromTileX, fromTileY, out site);

    /// <summary>Checks whether the player bound to <paramref name="connectionId"/> stands within reach of a cave mouth at <paramref name="tileX"/>, <paramref name="tileY"/>.</summary>
    public bool IsNearPortalTile(ulong connectionId, int tileX, int tileY) =>
        _parts.CavePortals.IsNearPortalTile(connectionId, tileX, tileY);

    /// <summary>Completes every queued command with a failure (host shutdown, ADR-017 D4).</summary>
    public void FailPendingCommands() => _parts.PendingCommandDrain.FailAll();

    /// <summary>Stops the generator's background builds once no tick runs again (ADR-045 D10).</summary>
    public bool StopBackgroundBuilds(TimeSpan timeout) => _parts.ChunkWorld.StopBackgroundBuilds(timeout);

    // Debug overrides (folded from AuthoritativeWorld.DebugOverrides.cs):
    // Developer-only overrides for the screenshot review tool: a forced spawn tile and a start hour. They come
    // from the host configuration (Debug builds only), never from a client packet.

    /// <summary>Gets the forced debug spawn position, if a debug override set one.</summary>
    internal Vector2? DebugSpawnPosition
    {
        get
        {
            lock (_gate)
            {
                return _parts.DebugArrival.SpawnPosition;
            }
        }
    }

    /// <summary>
    /// Applies developer-only overrides: resolves the debug spawn tile (explicit tile, else the nearest
    /// representative tile of a biome, else the world spawn, plus an offset) and winds the world clock to a
    /// start hour. Call once at boot, before players connect.
    /// </summary>
    /// <param name="overrides">The overrides read from the host configuration.</param>
    /// <returns>A one-line description of what was applied, for the boot log.</returns>
    /// <exception cref="ArgumentException">The biome name is unknown or no tile of it was found.</exception>
    public string ApplyDebugOverrides(WorldDebugOverrides overrides) =>
        _parts.DebugStaging.Apply(overrides);

    /// <summary>Gets the lock the world's state changes under.</summary>
    internal Lock Gate => _gate;

    /// <summary>Gets whether this world is the challenge tower.</summary>
    public bool IsTowerWorld => _parts.Traits.IsTower;

    /// <summary>Gets whether this world holds the party rifts.</summary>
    public bool IsRiftWorld => _parts.Traits.IsRift;

    /// <summary>Gets the world spawn tile coordinate.</summary>
    public (int TileX, int TileY) SpawnTile => TileSpace.TileOf(_parts.ChunkWorld.SpawnWorldPosition, this.TileSize);

    /// <inheritdoc cref="Construction.Permissions.BuildRightsRequests.Load"/>
    public void LoadBuildPermissions(IReadOnlyList<(ulong OwnerId, ulong GuestId)> grants) => _parts.BuildRightsRequests.Load(grants);

    /// <summary>Writes dirty chunk changes and player state to the stores.</summary>
    public Task FlushDirtyPersistenceAsync(CancellationToken ct = default) => _parts.Flush.FlushAsync(ct);

    /// <summary>Counts what a flush still has to write, one running now included.</summary>
    public UnsavedWorldRows CountUnsaved()
    {
        HashSet<Guid> characters = [];
        int chunks = this.AddUnsaved(characters);
        return new UnsavedWorldRows(characters.Count, chunks);
    }

    /// <summary>Adds this world's unsaved characters and returns how many of its chunks are unsaved.</summary>
    internal int AddUnsaved(HashSet<Guid> characters)
    {
        lock (_gate)
        {
            _parts.SaveQueue.AddUnsaved(_parts.Players.Everyone.Values, characters);
            characters.UnionWith(_parts.Owed.Ids);
            return _parts.ChunkRows.CountUnsavedLocked();
        }
    }

    /// <summary>Gets whether this world is the guild war battlefield.</summary>
    public bool IsWarWorld => _parts.Traits.IsWar;

    /// <summary>Gets whether this world lies under the ground of another.</summary>
    internal bool IsUnderground => _parts.Traits.IsUnderground;

    internal void CollectConnections(List<ulong> into)
    {
        lock (_gate)
        {
            foreach (KeyValuePair<ulong, PlayerState> pair in _parts.Players)
            {
                into.Add(pair.Key);
            }
        }
    }

    /// <summary>Gets whether a character that left this world still has to be saved here with the plots.</summary>
    internal bool OwesCharacterSaves
    {
        get
        {
            lock (_gate)
            {
                return _parts.Owed.Any;
            }
        }
    }

    /// <inheritdoc cref="Death.SurvivalRequests.IsPlayerDead"/>
    public bool IsPlayerDead(ulong connectionId) => _parts.SurvivalRequests.IsPlayerDead(connectionId);
}

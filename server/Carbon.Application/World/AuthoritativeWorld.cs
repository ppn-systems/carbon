// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Threading.Tasks;
using System.Threading;
using System;
using Carbon.Abstractions.Configuration;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World.Commerce;
using Carbon.Abstractions.World;
using Carbon.Application.World.Hosting.Composition;
using Carbon.Application.World.Actors;
using Carbon.Application.World.Combat;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Commerce;
using Carbon.Application.World.PlayerTrade;
using Carbon.Application.World.Players;
using Carbon.Application.World.Projectiles;
using Carbon.Application.World.Replication.Messages;
using Carbon.Application.World.Smelting;
using Carbon.Application.World.StatusEffects;
using Carbon.Application.World.Storage;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Entities;
using Carbon.Creatures;
using Carbon.Economy;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;
using Carbon.Maps.Building;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Props.Growth;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Progression.Characters;
using Carbon.Progression.Config;
using Carbon.Progression.Races;
using Carbon.Progression.Skills;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Carbon.Survival.Config;
using Carbon.Survival.Food;
using Carbon.Survival.Stamina;
using Microsoft.Extensions.Logging;

namespace Carbon.Application.World;

/// <summary>
/// Thread-safe authoritative world simulation coordinator bridging fixed-tick ECS physics,
/// AI monsters/NPCs, melee &amp; skill combat, inventory/crafting persistence, procedural chunk deltas,
/// Spatial AoI replication, and zero-allocation tick dispatches.
/// </summary>
public sealed partial class AuthoritativeWorld : IAuthoritativeWorld, IWorldCommandTarget
{
    /// <summary>Chunks streamed around each player, on each axis (the client requests the same ring).</summary>
    internal const int StreamChunkRadius = 2;

    /// <summary>
    /// Chunks around its own chunk a player may request, on each axis (audit SA-10): the stream radius plus one chunk of
    /// slack for the client's predicted position and requests in flight across a chunk boundary or a teleport.
    /// </summary>
    internal const int ChunkRequestReach = StreamChunkRadius + 1;

    internal const float DefaultEntityRadius = 7f;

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
        ArgumentNullException.ThrowIfNull(dependencies.OutboundSink);

        this.WorldId = dependencies.WorldId;
        this.WorldSeed = dependencies.WorldSeed;
        this.TileSize = dependencies.TileSize;
        this.Frequency = dependencies.Frequency;
        this.TickRate = dependencies.TickRate;
        _parts = WorldComposition.Compose(dependencies, _gate, this);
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
                return _parts.PropRegrowth.Rules;
            }
        }
    }

    /// <summary>Gets trading with village traders (ADR-025).</summary>
    public IWorldTradeService Trade => _parts.Trade;

    /// <inheritdoc/>
    public IWorldSmeltingService Smelting => _parts.Furnaces;

    /// <inheritdoc/>
    public IWorldStorageService Storage => _parts.Chests;

    /// <summary>Gets the chest service itself, for tests that seed and inspect chests.</summary>
    internal ChestService Chests => _parts.Chests;

    /// <inheritdoc/>
    public IWorldPlayerTradeService PlayerTrade => _parts.PlayerTrade;

    /// <inheritdoc/>
    public IWorldBountyService Bounties => _parts.WorldBounties;

    internal Task WaitForCodexHydrationAsync() => _parts.CodexLoader.WaitForPendingHydrationsAsync();

    /// <summary>Gets the status effect definitions the simulation currently runs on (ADR-029; immutable, swapped atomically).</summary>
    internal StatusEffectCatalog StatusEffects => _parts.StatusEffects.Catalog;

    /// <summary>Gets the progression tuning the simulation currently runs on (an immutable snapshot, swapped atomically).</summary>
    public ProgressionConfig Progression => _parts.ProgressionService.Config;

    /// <summary>Gets the economy the simulation currently runs on.</summary>
    internal GameEconomy? Economy
    {
        get
        {
            lock (_gate)
            {
                return _parts.Tables.Economy;
            }
        }
    }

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

    /// <inheritdoc/>
    public ulong WorldSeed { get; }

    /// <summary>Gets the world generator version.</summary>
    public static ushort GeneratorVersion => ProceduralWorldGenerator.GeneratorVersion;

    /// <summary>Gets the world generator (tests: villages are planned with the served <c>structures.json</c>).</summary>
    internal IWorldGenerator Generator => _parts.Generator;

    /// <summary>Gets the world's cave entrance resolver when present (shared across overworld and matching cavern zones).</summary>
    internal Carbon.Maps.Caverns.CaveEntranceResolver? CaveResolver => _parts.Generator.Caves;

    /// <summary>Gets the simulation, for tests that drive entities directly (kill and respawn guards).</summary>
    internal WorldSimulation Simulation => _parts.Simulation;

    /// <summary>Test seam: the creature systems, to start a monster attack directly.</summary>
    internal CreatureSystems Creatures => _parts.Creatures;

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
    internal Death.PlayerDeathService Death => _parts.Death;

    /// <summary>Test seam: what monsters forget when a player falls.</summary>
    internal MonsterAggro Aggro => _parts.Aggro;

    /// <inheritdoc/>
    public float TileSize { get; }

    /// <summary>Gets the macro terrain noise frequency.</summary>
    public float Frequency { get; }

    /// <inheritdoc/>
    public ushort TickRate { get; }

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public Vector2 DefaultSpawnWorldPosition => _parts.ChunkWorld.SpawnWorldPosition;

    /// <summary>The store this world's chunk rows come from.</summary>
    internal IChunkDeltaStore ChunkDeltaStore => _parts.ChunkDeltaStore;

    /// <summary>Gets where the build and door rights are kept, where they are kept at all.</summary>
    internal IBuildPermissionStore? BuildPermissionStore => _parts.BuildPermissionStore;

    /// <summary>Gets the finished parts, for the ports of this world.</summary>
    internal Hosting.WorldFeatures Features => _parts;

    /// <summary>Hydrates persisted chunk deltas and trader state from storage into the world before accepting players.</summary>
    public async Task InitializeFromStoreAsync(CancellationToken ct = default) =>
        await this.InitializeFromStoreAsync(await _parts.ChunkDeltaStore.LoadAllAsync(ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    /// <summary>The same, from chunk rows already read, which several worlds share.</summary>
    internal async Task InitializeFromStoreAsync(IReadOnlyList<ChunkDeltaRecord> deltas, CancellationToken ct)
    {
        IReadOnlyList<TraderStockRecord> sales = await _parts.TraderSales.ReadAsync(ct).ConfigureAwait(false);
        IReadOnlyList<FarmPlotRecord> plots = _parts.Fields is null ? [] : await _parts.Fields.Import.ReadAsync(this.WorldId, ct).ConfigureAwait(false);
        lock (_gate)
        {
            _parts.TraderSales.ImportLocked(sales);
            int otherGenerator = 0;
            for (int i = 0; i < deltas.Count; i++)
            {
                if (!string.Equals(deltas[i].WorldId, this.WorldId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                ChunkDelta domainDelta;
                try
                {
                    domainDelta = ChunkDelta.Deserialize(deltas[i].Payload, _parts.Clock.CurrentTick, _parts.ChunkWorld.Generator.Structures);
                }
                catch (FormatException ex)
                {
                    // An unreadable row is dropped, so the chunk comes back from its baseline (ADR-119). Boot never fails on a stored row.
                    if (_parts.Logger.IsEnabled(LogLevel.Warning))
                    {
                        _parts.Logger.LogWarning(
                            "Dropped the stored delta of chunk ({ChunkX}, {ChunkY}): {Reason}",
                            deltas[i].ChunkX,
                            deltas[i].ChunkY,
                            ex.Message);
                    }

                    continue;
                }

                if (domainDelta.Buildings.LeftOutStructureCount > 0 && _parts.Logger.IsEnabled(LogLevel.Warning))
                {
                    _parts.Logger.LogWarning(
                        "Left out {Count} stored structures of chunk ({ChunkX}, {ChunkY}): structures.json does not know their kind.",
                        domainDelta.Buildings.LeftOutStructureCount,
                        deltas[i].ChunkX,
                        deltas[i].ChunkY);
                }

                if (!_parts.ChunkWorld.ImportDelta(domainDelta))
                {
                    otherGenerator++;
                }
            }

            if (otherGenerator > 0 && _parts.Logger.IsEnabled(LogLevel.Warning))
            {
                _parts.Logger.LogWarning(
                    "Skipped {Count} stored chunk deltas of world {WorldId}: another generator version made them, so those chunks grow from the seed.",
                    otherGenerator,
                    this.WorldId);
            }

            Vector2 originSpawn = _parts.ChunkWorld.SpawnWorldPosition;
            _parts.ChunkWorld.UpdateAroundPosition(originSpawn, chunkRadius: StreamChunkRadius, evictionRadius: 8);
            _parts.Population.PopulateAround(originSpawn);

            // ADR-096 D8: a restart cancels battles; what broke is built again before the furnaces are counted.
            List<(int X, int Y)> rebuilt = _parts.RaidRecovery.CancelSavedLocked();
            _parts.Fields?.Import.Import(plots, rebuilt);

            // ADR-053: furnaces that were smelting when the world was saved carry on.
            _parts.FurnaceRebuild.RebuildLocked();
            _parts.Chests.RebuildLocked();
            _parts.Doors.CloseAutoOpenedLocked();

            // Last: who is watered takes the plots, the sprinklers built again and the rights, which WorldLoader loaded before this.
            _parts.Fields?.Import.RestoreSprinklers();
        }
    }

    /// <inheritdoc/>
    public byte GetZoneTier(float positionX, float positionY) =>
        WorldProgression.GetZoneTier(
            this.WorldSeed,
            (int)MathF.Floor(positionX / this.TileSize),
            (int)MathF.Floor(positionY / this.TileSize));

    /// <summary>Gets the doors a stopping server closes.</summary>
    internal ShutdownDoors Doors => _parts.ShutdownDoors;

    /// <summary>Gets how many character saves are queued and not yet written.</summary>
    internal int PendingSaveCount
    {
        get
        {
            lock (_gate)
            {
                return _parts.Persistence.PendingCount;
            }
        }
    }

    /// <summary>Test seam: the order of this world's tick.</summary>
    internal Hosting.WorldTickOrder TickOrder => _tick;

    /// <inheritdoc/>
    public void StepFixedTick()
    {
        lock (_gate)
        {
            _tick.RunLocked();
        }

        _tick.RunUnlocked();
    }

    /// <inheritdoc/>
    public long GetCharacterSaveStamp(Guid characterId) => _parts.CharacterWrites.FinishedCount(characterId);

    /// <inheritdoc/>
    public EnterWorldOutcome TryEnterWorld(ulong connectionId, CharacterRecord character, CharacterLook? look = null, long? saveStamp = null)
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
            return _parts.Persistence.IsHeld(characterId);
        }
    }

    /// <summary>The character's newest state now lives in another world: this one stops writing it.</summary>
    internal void HandOn(Guid characterId)
    {
        lock (_gate)
        {
            if (_parts.Record.TryGetPendingLocked(_parts.Players.Values, characterId, out CharacterRecord? pending))
            {
                _parts.Record.HandOnLocked(characterId, pending);
            }
        }
    }

    /// <inheritdoc/>
    public bool LeaveWorld(ulong connectionId)
    {
        lock (_gate)
        {
            return _parts.Linger.TryStayLocked(connectionId) || _parts.Departure.RemoveLocked(connectionId);
        }
    }

    /// <inheritdoc/>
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

    /// <inheritdoc/>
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
                    _parts.Seasons.ShowLocked(state, _parts.Clock.CurrentTick);
                    _parts.RunningHunts.ShowLocked(state);
                }
            }
        }
    }

    /// <inheritdoc/>
    public bool TryGetPendingCharacterSnapshot(Guid characterId, out CharacterRecord? character)
    {
        lock (_gate)
        {
            return _parts.Persistence.TryGetPending(_parts.Players.Values, characterId, out character);
        }
    }

    /// <inheritdoc/>
    public void EnqueueMoveInput(ulong connectionId, uint clientTick, Vector2 direction, bool sprint, bool jump = false)
    {
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y))
        {
            return;
        }

        _parts.MoveInputs.Enqueue(connectionId, clientTick, direction, sprint, jump);
    }

    /// <inheritdoc/>
    public OpStatus EnqueueAttackInput(ulong connectionId, ulong targetNetworkId, Vector2 aimWorldPosition, byte abilitySlot)
    {
        if (!float.IsFinite(aimWorldPosition.X) || !float.IsFinite(aimWorldPosition.Y))
        {
            return OpStatus.Invalid;
        }

        // The battlefield is closed to building and harvesting like a town, and open to the war's own blows (ADR-097).
        bool safeZone = _parts.Traits.IsSafeZone && !_parts.Traits.IsWar;
        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? state) || state.IsDead ||
                (safeZone && !_parts.Seasons.IsHoldingFireworkLocked(state, abilitySlot)))
            {
                return OpStatus.Forbidden;
            }

            state.PendingAttackFireworkOnly = safeZone;
            state.HasPendingAttack = true;
            state.HeldAttackSlot = -1;
            state.PendingAttackTargetId = targetNetworkId;
            state.PendingAttackAim = aimWorldPosition;
            state.PendingAttackAbility = abilitySlot;
            return OpStatus.Ok;
        }
    }

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitAllocateCharacterPointAsync(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.AllocateCharacterPoint, connectionId, (ushort)kind, targetId, amount);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitSkillTrainingAsync(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation) =>
        _parts.Commands.SubmitEntityCommandAsync(WorldCommandKind.SkillTraining, connectionId, npcNetworkId, skillId, (ushort)operation);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitEquipSkillAsync(ulong connectionId, byte slotIndex, ushort skillId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.EquipSkillSlot, connectionId, slotIndex, skillId, 0);

    /// <inheritdoc/>
    public ValueTask<WorldMutationOutcome> SubmitCharacterRespecAsync(ulong connectionId) =>
        _parts.Commands.SubmitAsync(WorldCommandKind.CharacterRespec, connectionId, 0);

    /// <summary>
    /// Allocates potential points to an attribute. Synchronous form used by the tick and tests; handlers use
    /// <see cref="SubmitAllocateCharacterPointAsync"/> (ADR-017).
    /// </summary>
    public OpStatus TryAllocateCharacterPoint(ulong connectionId, PointAllocationKind kind, ushort targetId, ushort amount = 1)
    {
        int requested = Math.Clamp((int)amount, 1, 1000);

        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_parts.Simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus allocStatus = kind switch
            {
                PointAllocationKind.Attribute => _parts.ProgressionService.TryAllocateAttribute(state, (PrimaryAttributeId)targetId, (ushort)requested),
                PointAllocationKind.Skill => _parts.ProgressionService.TryAllocateSkill(state, targetId, requested),
                _ => OpStatus.Invalid,
            };
            if (allocStatus != OpStatus.Ok)
            {
                return allocStatus;
            }

            _parts.Updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>
    /// Resets all 9 allocated primary attributes to <c>0</c> and refunds 100% of spent Potential (<c>TN</c>) by
    /// consuming one <c>ResetsAttributes</c> consumable from the backpack (free in Creative Mode; ADR-081).
    /// Synchronous form used by the tick and tests; handlers use <see cref="SubmitCharacterRespecAsync"/>.
    /// </summary>
    public OpStatus TryCharacterRespec(ulong connectionId)
    {
        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_parts.Simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (state.Progression.GetTotalSpentAttributePoints() == 0)
            {
                return OpStatus.Conflict;
            }

            ushort elixirSlot = ushort.MaxValue;
            uint elixirItemId = 0U;
            if (!state.IsCreative)
            {
                int bagLimit = Math.Min(PlayerInventoryLayout.BagLimit, state.Inventory.Capacity);
                ushort held = state.Session.SelectedHotbarSlot;
                if (held < bagLimit && IsRespecElixirSlot(state.Inventory.GetSlot(held), out uint heldItemId))
                {
                    elixirSlot = held;
                    elixirItemId = heldItemId;
                }
                else
                {
                    for (ushort i = 0; i < bagLimit; i++)
                    {
                        if (IsRespecElixirSlot(state.Inventory.GetSlot(i), out uint candidateId))
                        {
                            elixirSlot = i;
                            elixirItemId = candidateId;
                            break;
                        }
                    }
                }

                if (elixirSlot == ushort.MaxValue)
                {
                    return OpStatus.NotFound;
                }
            }

            OpStatus resetStatus = _parts.ProgressionService.TryResetAttributes(state, out _);
            if (resetStatus != OpStatus.Ok)
            {
                return resetStatus;
            }

            if (!state.IsCreative)
            {
                _ = state.Inventory.TryConsumeOne(elixirSlot, out ItemSlot updatedSlot);
                _parts.Codex.RecordItemDiscoveredLocked(state, elixirItemId);
                _parts.Changes.MarkDirty(state, inventoryChanged: true);
                _parts.Outbound.Pending.SlotChanges.Add(new OutboundSlotChange(connectionId, elixirSlot, updatedSlot));
            }

            if (_parts.Simulation.Entities.HasTransform(state.Entity))
            {
                Vector2 pos = _parts.Simulation.Entities.GetTransform(state.Entity).Position;
                _parts.Updates.StageEquipment(state, pos);
                _parts.Combat.QueueSkillCast(pos, Vector2.UnitX, state.Session.PlayerNetworkId, (byte)SkillCatalog.VitalSurgeId);
            }

            _parts.Updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;

        bool IsRespecElixirSlot(in ItemSlot slot, out uint itemId)
        {
            itemId = slot.ItemId;
            return !slot.IsEmpty &&
                   slot.Quantity > 0 &&
                   _parts.Tables.ItemRules.Items.TryGet(slot.ItemId, out ItemArchetype? def) &&
                   def.ResetsAttributes;
        }
    }

    /// <summary>
    /// Starts, skips with Diamonds, or cancels timed skill training at a Skill Master NPC (ADR-080).
    /// </summary>
    public OpStatus TrySkillTraining(ulong connectionId, ulong npcNetworkId, ushort skillId, Carbon.Contracts.Entities.SkillTrainingOp operation)
    {
        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_parts.Simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            if (operation == Carbon.Contracts.Entities.SkillTrainingOp.Start || npcNetworkId != 0UL)
            {
                if (!_parts.ActorsByNetworkId.TryGetValue(npcNetworkId, out NpcActorProfile npcMeta) ||
                    npcMeta.Kind != EntityKind.Npc ||
                    (_parts.Npcs.GetSpec(npcMeta.ArchetypeId).Capabilities & NpcCapabilities.SkillMaster) == 0)
                {
                    return OpStatus.Invalid;
                }

                if (!_parts.Simulation.TryGetEntityByNetworkId(npcNetworkId, out Entity npcEntity) ||
                    !_parts.Simulation.Entities.HasTransform(state.Entity) ||
                    !_parts.Simulation.Entities.HasTransform(npcEntity) ||
                    Vector2.DistanceSquared(
                        _parts.Simulation.Entities.GetTransform(state.Entity).Position,
                        _parts.Simulation.Entities.GetTransform(npcEntity).Position) > EconomyService.VendorRangeSq)
                {
                    return OpStatus.Forbidden;
                }
            }

            long utcNowMs = _parts.Time.GetUtcNow().ToUnixTimeMilliseconds();
            OpStatus opStatus = operation switch
            {
                Carbon.Contracts.Entities.SkillTrainingOp.Start => _parts.ProgressionService.TryStartSkillTraining(state, skillId, utcNowMs),
                Carbon.Contracts.Entities.SkillTrainingOp.SkipWithDiamonds => _parts.ProgressionService.TrySkipSkillTraining(state, utcNowMs),
                Carbon.Contracts.Entities.SkillTrainingOp.Cancel => _parts.ProgressionService.TryCancelSkillTraining(state),
                _ => OpStatus.Invalid,
            };
            if (opStatus != OpStatus.Ok)
            {
                return opStatus;
            }

            _parts.Updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
    }

    /// <summary>
    /// Assigns or clears an active skill bar slot (<c>0..8</c>); runs on the world tick (ADR-048).
    /// </summary>
    public OpStatus TryEquipSkillSlot(ulong connectionId, byte slotIndex, ushort skillId)
    {
        if (slotIndex >= CharacterProgressionState.MaxEquippedSkillSlots)
        {
            return OpStatus.Invalid;
        }

        lock (_gate)
        {
            if (!_parts.Players.TryGetByConnection(connectionId, out PlayerState? state) ||
                state.IsDead ||
                !_parts.Simulation.Entities.IsAlive(state.Entity))
            {
                return OpStatus.Forbidden;
            }

            OpStatus equipStatus = _parts.ProgressionService.TryEquipSkill(state, slotIndex, skillId);
            if (equipStatus != OpStatus.Ok)
            {
                return equipStatus;
            }

            _parts.Updates.StageStats(state, leveledUp: false);
        }

        return OpStatus.Ok;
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
    internal async Task FlushTransferredPlayerAsync(CharacterRecord transferredRecord, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transferredRecord);

        // Before the first await: a save that fails must leave the record to be retried with the plots.
        lock (_gate)
        {
            _parts.Owed.HoldTransfer(transferredRecord);
        }

        await _parts.HuntFlush.FlushAsync(ct).ConfigureAwait(false);
        await _parts.Rift.SaveRiftProgressAsync(ct).ConfigureAwait(false); // Before the wallet it paid into.
        await _parts.Saves.SaveTransferredAsync(transferredRecord, ct).ConfigureAwait(false);
        await _parts.WorldBounties.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
        await _parts.CodexSaver.FlushCharacterDirtyAsync(transferredRecord.Id, ct).ConfigureAwait(false);
    }

    /// <summary>Checks whether <paramref name="tileX"/>, <paramref name="tileY"/> is a valid cave portal in this world.</summary>
    public bool TryResolveCavePortalAt(int tileX, int tileY, out Carbon.Maps.Caverns.CaveEntranceSite site)
    {
        if (_parts.Generator.Caves is { } caves)
        {
            (int cx, int cy) = Carbon.Maps.Caverns.CaveEntranceResolver.CellOfTile(tileX, tileY);
            Carbon.Maps.Caverns.CaveEntranceSite candidate = caves.GetCell(cx, cy);
            if (candidate.Exists && candidate.TileX == tileX && candidate.TileY == tileY)
            {
                site = candidate;
                return true;
            }
        }

        site = default;
        return false;
    }

    /// <summary>Finds the nearest cave entrance/exit site in this world within 8 cells of <paramref name="fromTileX"/>, <paramref name="fromTileY"/>.</summary>
    internal bool TryFindNearestCaveSite(int fromTileX, int fromTileY, out Carbon.Maps.Caverns.CaveEntranceSite site)
    {
        if (_parts.Generator.Caves is { } caves)
        {
            return caves.TryFindNearest(fromTileX, fromTileY, maxCellRadius: 8, out site);
        }

        site = default;
        return false;
    }

    /// <summary>Checks whether the player bound to <paramref name="connectionId"/> stands within reach of a cave mouth at <paramref name="tileX"/>, <paramref name="tileY"/>.</summary>
    public bool IsNearPortalTile(ulong connectionId, int tileX, int tileY)
    {
        lock (_gate)
        {
            return _parts.Players.TryGetByConnection(connectionId, out PlayerState? state) &&
                InteractionReach.Of(StructureKind.CaveEntrance).Covers(
                    _parts.Simulation.Entities.GetTransform(state.Entity).Position, this.TileSize, tileX, tileY);
        }
    }

    /// <inheritdoc/>
    public ValueTask<WorldTransferOutcome> SubmitPortalInteractAsync(
        ulong connectionId,
        string targetWorldId,
        int portalTileX,
        int portalTileY) =>
        ValueTask.FromResult(WorldTransferOutcome.Failed(OpStatus.NotFound));

    /// <inheritdoc/>
    public async ValueTask<WaystoneListOutcome> SubmitWaystoneCommandAsync(
        ulong connectionId,
        Carbon.Contracts.Maps.WaystoneCommandKind kind,
        int tileX,
        int tileY,
        string name)
    {
        if (kind == Carbon.Contracts.Maps.WaystoneCommandKind.Rename)
        {
            WorldMutationOutcome renamed = await this.SubmitWaystoneRenameAsync(connectionId, tileX, tileY, name).ConfigureAwait(false);
            if (renamed.Status != OpStatus.Ok)
            {
                return WaystoneListOutcome.Failed(renamed.Status);
            }
        }

        AuthoritativeWorld[] alone = [this];
        return FastTravel.WaystoneLists.Build(this, alone, this, connectionId, tileX, tileY);
    }

    /// <inheritdoc/>
    public void FailPendingCommands()
    {
        _parts.Commands.FailAll(OpStatus.Conflict);
        _parts.Trade.FailPendingCommands();
        _parts.Furnaces.FailPendingCommands();
        _parts.Chests.FailPendingCommands();
        lock (_gate)
        {
            _parts.GuildVault.Commits.CloseLocked();
            _parts.Auction.Commits.CloseLocked();
            _parts.Mail.Commits.CloseLocked();
        }

        _parts.PlayerTrade.FailPendingCommands();
        _parts.Duels.FailPendingCommands();
        this.War?.Inbox.FailPendingCommands();
        lock (_gate)
        {
            // No more ticks: end duels so the final flush saves restored players, and let the lingering leave.
            _parts.Duels.CancelAllLocked();
            _parts.Linger.CloseLocked();
        }

        _parts.LuckyWheel.FailPending();
        _parts.Tower.FailPendingTowerPayments();
        _parts.Chat.FailNearbyLookups();
        _parts.Admin.FailPending();
    }

    /// <inheritdoc/>
    public bool StopBackgroundBuilds(TimeSpan timeout) =>
        (_parts.Generator as ProceduralWorldGenerator)?.StopBackgroundBuilds(timeout) ?? true;

    /// <inheritdoc/>
    public bool IsBagFrozen(ulong connectionId) => _parts.BagLocks.IsBagFrozen(connectionId);

    /// <inheritdoc cref="BagLocks.IsBagLocked"/>
    public bool IsBagLocked(ulong connectionId) => _parts.BagLocks.IsBagLocked(connectionId);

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
    public string ApplyDebugOverrides(WorldDebugOverrides overrides)
    {
        ArgumentNullException.ThrowIfNull(overrides);
        if (!overrides.IsActive)
        {
            return "none";
        }

        lock (_gate)
        {
            (int spawnX, int spawnY) = _parts.ChunkWorld.SpawnTile;
            bool movesSpawn = false;
            if (_parts.Generator is ProceduralWorldGenerator procGen)
            {
                (spawnX, spawnY) = DebugSpawnResolver.Resolve(procGen, _parts.ChunkWorld.SpawnTile, overrides, out movesSpawn);
                if (movesSpawn)
                {
                    _parts.DebugArrival.SpawnPosition = new Vector2((spawnX + 0.5f) * this.TileSize, (spawnY + 0.5f) * this.TileSize);
                }
            }
            else if (overrides.SpawnTile is (int tileX, int tileY))
            {
                // A hand-crafted hub (Skyhaven, ADR-050) has no biomes or villages to search, but an exact tile still works.
                (spawnX, spawnY) = (tileX, tileY);
                movesSpawn = true;
                _parts.DebugArrival.SpawnPosition = new Vector2((spawnX + 0.5f) * this.TileSize, (spawnY + 0.5f) * this.TileSize);
            }

            _parts.DebugArrival.StartLevel = overrides.StartLevel ?? 0;
            _parts.DebugArrival.StatusEffects = overrides.StatusEffects;
            if (overrides.StartHour is float hour)
            {
                // The clock is a pure function of the tick (WorldProgression), so the start hour is a tick offset.
                float hoursAhead = (((hour - WorldProgression.DefaultStartHour) % 24f) + 24f) % 24f;
                double seconds = hoursAhead / 24.0 * WorldProgression.DefaultDayLengthSeconds;
                _parts.Clock.WindTo((ulong)Math.Round(seconds * this.TickRate));
            }

            int staged = (overrides.UseTreeStages ? _parts.PropRegrowth.StageTreesAroundLocked(spawnX, spawnY) : 0) +
                (overrides.UsePlantedGrove ? _parts.PropRegrowth.PlantGroveLocked(spawnX, spawnY) : 0);
            if (overrides.UseFurnace)
            {
                this.PlaceDebugFurnaceLocked(spawnX, spawnY);
            }

            if (overrides.UseFarmField)
            {
                _parts.Fields?.Debug.Plant(spawnX, spawnY);
            }

            if (overrides.UseMeeting)
            {
                DebugMeeting.Stage(_parts.VillagerSpawner, spawnX, spawnY);
            }

            if (Carbon.Economy.Seasons.SeasonCodes.TryParse(overrides.Season, out Carbon.Contracts.Common.SeasonKind forced))
            {
                _parts.Seasons.Switch.Force(forced);
            }

            string spawnText = movesSpawn ? $"{spawnX},{spawnY}" : "default";
            string hourText = overrides.StartHour?.ToString("0.##", CultureInfo.InvariantCulture) ?? "default";
            return $"spawn={spawnText}, startHour={hourText}, startLevel={overrides.StartLevel?.ToString(CultureInfo.InvariantCulture) ?? "default"}, treeStages={staged}";
        }
    }

    /// <summary>
    /// Debug screenshots (<c>CARBON_DEBUG_FURNACE</c>, ADR-053): a furnace two tiles east of the spawn with copper ore, coal
    /// and two finished ingots, burning from the first tick.
    /// </summary>
    private void PlaceDebugFurnaceLocked(int spawnX, int spawnY)
    {
        int x = spawnX + 2;
        int y = spawnY;
        _parts.ChunkWorld.Buildings.ForcePlaceStructure(x, y, StructureKind.Furnace);
        ItemCatalog items = _parts.Tables.ItemRules.ItemCatalog;
        if (!_parts.ChunkWorld.TryGetDelta(Chunk2D.ToChunkCoord(x), Chunk2D.ToChunkCoord(y), out ChunkDelta? delta) || delta is null ||
            !items.TryGetByCode("copper_ore", out ItemCatalogEntry? ore) ||
            !items.TryGetByCode("coal", out ItemCatalogEntry? coal) ||
            !items.TryGetByCode("copper_ingot", out ItemCatalogEntry? ingot))
        {
            return;
        }

        FurnaceState loaded = new()
        {
            InputItemId = (ushort)ore.Id,
            InputCount = 12,
            FuelItemId = (ushort)coal.Id,
            FuelCount = 3,
            OutputItemId = (ushort)ingot.Id,
            OutputCount = 2,
        };
        delta.Contents.SetFurnace(Chunk2D.ToLocalCoord(x), Chunk2D.ToLocalCoord(y), in loaded);
        _parts.FurnaceRebuild.RebuildLocked();
    }

}

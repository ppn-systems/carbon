// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Travel;
using Carbon.Desktop.Abstractions.World.Towers;
using Carbon.Desktop.Abstractions.World.Rifts;
using Carbon.Desktop.Abstractions.World.Crafting;
using Carbon.Desktop.Abstractions.World.Pets;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Abstractions.World.Seasons;
using Carbon.Desktop.Abstractions.World.Bosses;
using Carbon.Desktop.Abstractions.World.Lightning;
using Carbon.Desktop.Abstractions.World.Defence;
using Carbon.Desktop.Abstractions.World.Treasure;
using Carbon.Desktop.Abstractions.World.Farming;
using Carbon.Desktop.Abstractions.World.Fishing;
using System;
using Carbon.Desktop.Abstractions.World.Construction;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Identity.Characters;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Mail;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.StatusEffects;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Achievements;
using Carbon.Desktop.Abstractions.World.Bounties;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Repair;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Containers;
using Carbon.Maps.Building;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using Carbon.Simulation.ECS;
using Carbon.Simulation.World;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Online-only dual-transport multiplayer client session.
/// Runs reliable transactions over <see cref="TcpSession"/> (X25519 ECDH + AEAD) and streams
/// low-latency movement/combat state over Authenticated UDP (<see cref="DatagramSession"/>),
/// with automatic TCP fallback, background UDP auto-reconnect, prediction reconciliation, and snapshot interpolation.
/// </summary>
public sealed partial class MultiplayerSession : IWorldSession, IFigureForgetting
{
    private readonly SessionComposition _parts;
    private readonly ServerConnection _connection;
    private readonly AutomaticSignIn _automaticSignIn;
    private readonly Action _onConnectionLost;
    private readonly Func<Task> _reconnect;
    private int _disposedFlag;

    /// <inheritdoc/>
    public IFishingSession Fishing => _parts.Services.Fishing;

    /// <inheritdoc/>
    public IFarmingSession Farming => _parts.Services.Farming;

    /// <inheritdoc/>
    public ITreasureSession Treasure => _parts.Services.Treasure;

    /// <inheritdoc/>
    public IDefenceSession Defence => _parts.Services.Defence;

    /// <inheritdoc/>
    public ILightningSession Lightning => _parts.Services.Lightning;

    /// <inheritdoc/>
    public IWorldBossSession WorldBoss => _parts.Services.WorldBoss;

    /// <inheritdoc/>
    public IDeathSession Death => _parts.Services.Death;

    /// <inheritdoc/>
    public IQuestSession Quests => _parts.Services.Quests;

    /// <inheritdoc/>
    public ISeasonSession Season => _parts.Services.Season;

    /// <inheritdoc/>
    public IPetSession Pets => _parts.Services.Pets;

    /// <inheritdoc/>
    public ICodexSession Codex => _parts.Services.Codex;

    /// <inheritdoc/>
    public IBountySession Bounties => _parts.Services.Bounties;

    /// <inheritdoc/>
    public IAchievementSession Achievements => _parts.Services.Achievements;

    /// <inheritdoc/>
    public ITraderSession Trading => _parts.Services.Trading;

    /// <inheritdoc/>
    public IRepairSession Repair => _parts.Services.Repair;

    /// <inheritdoc/>
    public IFurnaceSession Smelting => _parts.Services.Smelting;

    /// <inheritdoc/>
    public IAuctionSession Auction => _parts.Services.Auction;

    /// <inheritdoc/>
    public IMailSession Mail => _parts.Services.Mail;

    /// <inheritdoc/>
    public IChestSession Storage => _parts.Services.Chest;

    /// <inheritdoc/>
    public IPlayerTradeSession PlayerTrade => _parts.Services.PlayerTrade;

    /// <inheritdoc/>
    public IDuelSession Duels => _parts.Services.Duels;

    /// <inheritdoc/>
    public IGuildWarSession GuildWars => _parts.Services.GuildWars;

    /// <inheritdoc/>
    public IPartySession Parties => _parts.Services.Party;

    /// <inheritdoc/>
    public IChatSession Chat => _parts.Services.Chat;

    /// <inheritdoc/>
    public ISocialSession Social => _parts.Services.Social;

    /// <inheritdoc/>
    public string GetGuildTag(string playerName) => _parts.Services.Social.GetGuildTag(playerName);

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiplayerSession"/> class.
    /// </summary>
    /// <param name="server">The server to reach and the sign-in.</param>
    /// <param name="paths">Where the client keeps its caches.</param>
    /// <param name="time">The clock of the connection's waits and deadlines; the machine's when omitted.</param>
    public MultiplayerSession(ServerOptions server, PathOptions paths, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(paths);
        _parts = new SessionComposition(server, paths, time ?? TimeProvider.System);
        _connection = _parts.Core.Connection;
        SessionPartingList.List(_parts);
        _onConnectionLost = this.OnConnectionLost;
        WorldEntry entry = _parts.Scene.Entry;
        LocalAvatar avatar = _parts.Core.Avatar;
        HeroRejoin hero = new(() => avatar.IsReady && avatar.CharacterId != Guid.Empty, entry.RejoinAsync);
        _reconnect = () => _connection.Reconnect.RunAsync(hero);
        _automaticSignIn = new AutomaticSignIn(server, _parts.Core.SignIn, _parts.Core.Roster, _parts.Core.GameData, entry);
    }

    /// <summary>Gets the parts of the session (tests).</summary>
    internal SessionComposition Parts => _parts;

    internal ReplicatedWorld ReplicatedWorld => _parts.Core.World;

    /// <summary>Gets the connection (tests and tools).</summary>
    internal ServerConnection Connection => _connection;

    /// <summary>Gets the way into a world (tests).</summary>
    internal WorldEntry Entry => _parts.Scene.Entry;

    /// <summary>Gets the zone the player is in (tests).</summary>
    internal ZoneWorldSession Zone => _parts.Scene.Zone;

    /// <summary>Gets what asks for the chunks (tests).</summary>
    internal ChunkDeltaFetch ChunkFetch => _parts.Scene.ChunkFetch;

    /// <summary>Gets who forgets when (tests).</summary>
    internal SessionPartings PartingList => _parts.Core.Partings;

    /// <inheritdoc/>
    public ChunkWorld2D ChunkWorld =>
        _parts.Core.World.ChunkWorld ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public WorldSimulation Simulation =>
        _parts.Core.World.Simulation ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public Entity LocalPlayer => _parts.Core.Avatar.Entity;

    /// <inheritdoc/>
    public Vector2 LocalPlayerInterpolatedPosition => _parts.Core.Avatar.Position;

    /// <inheritdoc/>
    public float LocalPlayerJumpHeight => _parts.Core.Avatar.JumpHeight;

    /// <inheritdoc/>
    public bool IsReady => _parts.Core.Avatar.IsReady;

    /// <inheritdoc/>
    public string ActiveCharacterName => _parts.Core.Avatar.CharacterName;

    /// <inheritdoc/>
    public Guid ActiveCharacterId => _parts.Core.Avatar.CharacterId;

    /// <inheritdoc/>
    public IReadOnlyList<RemoteEntityView> RemoteEntities => _parts.Scene.Pictures.Views;

    /// <inheritdoc/>
    int IFigureForgetting.TimesForgotten => _parts.Core.World.Entities.TimesForgotten;

    /// <inheritdoc/>
    public int CopyDyingMonstersTo(Span<DyingMonsterView> destination) => _parts.Scene.Pictures.CopyDyingMonstersTo(destination);

    /// <inheritdoc/>
    public void SetLockedTarget(ulong networkId) => _parts.Core.World.Entities.Target.Choose(networkId);

    /// <inheritdoc/>
    public bool CycleNearestHostileTarget(float maxRange = 340f) =>
        _parts.Core.Avatar.IsReady && _parts.Core.World.Entities.Target.ChooseNextHostile(_parts.Core.Avatar.Position, maxRange);

    /// <inheritdoc/>
    public float LocalPlayerHealth => _parts.Core.Local.Vitals.Health;

    /// <inheritdoc/>
    public float LocalPlayerMaxHealth => _parts.Core.Local.Vitals.MaxHealth;

    /// <inheritdoc/>
    public ulong LocalPlayerPower => _parts.Core.Local.Vitals.Power;

    /// <inheritdoc/>
    public ulong LocalPlayerPotential => _parts.Core.Local.Vitals.Potential;

    /// <inheritdoc/>
    public float LocalPlayerMana => _parts.Core.Local.Vitals.Mana;

    /// <inheritdoc/>
    public float LocalPlayerMaxMana => _parts.Core.Local.Vitals.MaxMana;

    /// <inheritdoc/>
    public float LocalPlayerStamina => _parts.Hero.Locomotion.Stamina.Current;

    /// <inheritdoc/>
    public float LocalPlayerMaxStamina => _parts.Core.Local.Vitals.MaxStamina;

    /// <inheritdoc/>
    public long LocalPlayerGold => _parts.Core.Local.Purse.Gold;

    /// <inheritdoc/>
    public long LocalPlayerDiamonds => _parts.Core.Local.Purse.Diamonds;

    /// <inheritdoc/>
    public INeedsView Needs => _parts.Core.Local.Needs;

    /// <inheritdoc/>
    public CharacterTraits LocalCharacterTraits => _parts.Core.Local.Growth.Traits;

    /// <inheritdoc/>
    public ISkillWaitsView Waits => _parts.Core.Local.Waits;

    /// <inheritdoc/>
    public byte SelectedHotbarSlot => _parts.Carried.Bag.SelectedSlot;

    /// <inheritdoc/>
    public InventoryContainer Inventory => _parts.Carried.Bag.Container;

    /// <inheritdoc/>
    public ItemSlot GetInventorySlot(int slotIndex) => _parts.Carried.Bag.GetSlot(slotIndex);

    /// <inheritdoc/>
    public bool IsInventoryLoaded => _parts.Carried.Bag.HasArrived;

    /// <inheritdoc/>
    public void CopyInventorySlots(Span<ItemSlot> destination) => _parts.Carried.Bag.CopySlots(destination);

    /// <inheritdoc/>
    public int CountInStorage(uint itemId) => _parts.Services.Chest.CountInStorage(itemId);

    /// <inheritdoc/>
    public int StorageRevision => _parts.Services.Chest.StorageRevision;

    /// <inheritdoc/>
    public IReadOnlyList<LocalStatusEffect> LocalStatusEffects => _parts.Core.StatusEffects.Effects;

    /// <inheritdoc/>
    public StatusEffectCatalog StatusEffectDefinitions => _parts.Core.StatusEffects.Definitions;

    /// <inheritdoc/>
    public IReadOnlyList<string> MonsterIds => _parts.Core.GameData.EntityNames.MonsterIds;

    /// <inheritdoc/>
    public string? ResolveMonsterNameKey(ushort archetypeId) => _parts.Core.MonsterNameKey(archetypeId);

    /// <inheritdoc/>
    public ulong LockedTargetNetworkId => _parts.Core.World.Entities.Target.NetworkId;

    /// <inheritdoc/>
    public IForgeSession Forge => _parts.Hero.Forge;

    /// <inheritdoc/>
    public ILuckyWheelSession LuckyWheel => _parts.Hero.LuckyWheel;

    /// <inheritdoc/>
    public IRiftSession Rift => _parts.Services.Rift;

    /// <inheritdoc/>
    public ITowerSession Tower => _parts.Services.Tower;

    /// <inheritdoc/>
    public ITravelSession Travel => _parts.Services.Travel;

    /// <inheritdoc/>
    public bool LocalPlayerStaminaExhausted => _parts.Hero.Locomotion.Stamina.IsExhausted;

    /// <inheritdoc/>
    public float LocalPlayerStaminaFlash => _parts.Hero.Locomotion.Stamina.Flash;

    /// <inheritdoc/>
    public WaterView LocalWater => _parts.Hero.Locomotion.Water;

    /// <inheritdoc/>
    public bool IsNearForgeStation(float maxDistance = InteractionReach.TalkPx) => _parts.Hero.Stations.IsNearForgeStation(maxDistance);

    /// <inheritdoc/>
    public int GetRepairStationTier(RepairVenue venue) => _parts.Hero.Stations.GetRepairStationTier(venue);

    /// <inheritdoc/>
    public bool IsConnected => _connection.IsConnected;

    /// <summary>Gets a value indicating whether the session has authenticated an account.</summary>
    internal bool IsAuthenticated => _connection.IsAuthenticated;

    /// <summary>Gets a value indicating whether the authenticated UDP fast channel is connected.</summary>
    internal bool IsUdpActive => _connection.IsUdpActive;

    /// <inheritdoc/>
    public ChunkWorld2D? TryGetChunkWorld()
    {
        lock (_parts.Core.World.Gate)
        {
            return _parts.Core.World.ChunkWorld is not null && _parts.Core.World.Simulation is not null && _parts.Core.World.Simulation.Entities.IsAlive(_parts.Core.Avatar.Entity)
                ? _parts.Core.World.ChunkWorld
                : null;
        }
    }

    /// <inheritdoc/>
    public CharacterLook LocalPlayerLook => _parts.Core.Local.Growth.Look;

    /// <inheritdoc/>
    public SessionLinkState LinkState => _connection.LinkState;

    /// <inheritdoc/>
    public PingReading Ping => _connection.Ping.Reading;

    /// <inheritdoc/>
    public void MeasurePing() => _connection.Ping.Step();

    /// <inheritdoc/>
    public ulong WorldSeed => _parts.Core.World.Seed;

    /// <inheritdoc/>
    public string WorldId => _parts.Core.World.Id;

    /// <inheritdoc/>
    public IReadOnlyList<string> KnownWorldIds => _parts.Core.GameData.KnownWorldIds;

    /// <inheritdoc/>
    public WorldKind WorldKind => _parts.Core.World.Kind;

    /// <summary>Gets the active terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _parts.Core.World.GeneratorKind;

    /// <inheritdoc/>
    public ISkyView Sky => _parts.Scene.Sky;

    /// <inheritdoc/>
    public RestPicture LocalRest
    {
        get
        {
            lock (_parts.Core.World.Gate)
            {
                return _parts.Core.Local.Rest.IsIdle
                    ? default
                    : _parts.Core.Local.Rest.Picture(_parts.Core.World.ChunkWorld, this.LocalPlayerInterpolatedPosition);
            }
        }
    }

    /// <inheritdoc/>
    public void SetStillFigures(bool still) => _parts.Scene.RemoteFrames.Still = still;

    /// <inheritdoc/>
    public IHeroGrowth Growth => _parts.Hero.Growth;

    /// <inheritdoc/>
    public IHeroPose Pose => _parts.Carried.Action;

    /// <inheritdoc/>
    public ICombatEventFeed Events => _parts.Core.Feedback;

    /// <inheritdoc/>
    public IChunkChanges ChunkChanges => _parts.Core.World.Changed;

    /// <inheritdoc/>
    public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => _parts.Core.GameData.Npcs.Current.GetSpec(archetypeId).Capabilities;

    /// <inheritdoc/>
    public byte GetZoneTier(int tileX, int tileY) => Carbon.Maps.Generators.WorldProgression.GetZoneTier(this.WorldSeed, tileX, tileY);

    /// <inheritdoc/>
    public float BuildReachTiles => _parts.Core.GameData.Structures.Current?.Rules.PlacementReachTiles ?? 0f;

    /// <inheritdoc/>
    public StructureCatalog? StructureDefinitions => _parts.Core.GameData.Structures.Current;

    /// <inheritdoc/>
    public void CopyConstructionMarkers(List<ConstructionMarker> destination) => _parts.Scene.Construction.CopyConstructionMarkers(destination);

    /// <inheritdoc/>
    public BuildOutcomeCode PreviewPlacement(int tileX, int tileY, StructureKind type, StructureRotation rotation, out int width, out int height) =>
        _parts.Scene.Construction.PreviewPlacement(tileX, tileY, type, rotation, out width, out height);

    /// <inheritdoc/>
    public byte LocalPlayerCosinessLevel => _parts.Scene.Comfort.Level;

    /// <inheritdoc/>
    public IBuildingRequests Building => _parts.Scene.Building;

    /// <summary>Applies queued network world mutations on the calling (main) thread, under the world lock.</summary>
    private void DrainWorldInbox()
    {
        _parts.Core.World.Drain(_parts.Scene.Inbox);
        _parts.Scene.ChunkFetch.RequestChangedStructureChunks();
    }

    private void StepConnection()
    {
        if (this.IsReady)
        {
            _connection.Step(_parts.Core.Avatar.CharacterId != Guid.Empty, _onConnectionLost, _reconnect);
        }
    }

    private void OnConnectionLost()
    {
        Departure lost = new(Partings.LinkLost);
        _parts.Core.Partings.RunFree(in lost);
        lock (_parts.Core.World.Gate)
        {
            _parts.Core.Partings.RunLocked(in lost);
            _parts.Core.Feedback.Notices.Add(HudNotice.Error(GameText.Get("net.connection_lost")));
        }
    }

    /// <summary>Gets the class of one feature, for tests and the capture tool.</summary>
    internal T Feature<T>()
        where T : SessionFeature => _parts.Features.Get<T>();

    /// <summary>Gets what waits for the frame to show it (tests).</summary>
    internal SessionFeedback Feedback => _parts.Core.Feedback;

    /// <inheritdoc/>
    public void HoldWorld(bool held) => _parts.Core.WorldTime.Hold(held);

    /// <inheritdoc/>
    public void Update(double dt, Vector2 moveDir, bool sprint, bool jump = false)
    {
        if (!this.IsReady)
        {
            return;
        }

        this.DrainWorldInbox();
        this.StepConnection();

        // A paused world: nothing is stepped, and nothing is asked that the server could not answer (ADR-199 D5).
        if (_parts.Core.WorldTime.IsHeld)
        {
            return;
        }

        _parts.Hero.Movement.QueueJump(jump);
        float fdt = (float)dt;

        _parts.Core.StatusEffects.Tick(fdt);

        lock (_parts.Core.World.Gate)
        {
            _parts.Carried.Action.TickTimers(fdt);
            _parts.Hero.ForgeResults.TickLocked(fdt);
            _parts.Carried.Action.TickAction(fdt, _parts.Core.World.Simulation is { } running && running.Entities.HasVelocity(_parts.Core.Avatar.Entity) &&
                ActorGait.IsDrawnWalking(running.Entities.GetVelocity(_parts.Core.Avatar.Entity).Linear));
            _parts.Carried.Bag.AgeLocked(fdt);
            _parts.Carried.Gains.StepLocked(fdt);
            _parts.Core.Local.Waits.Tick(fdt);
            _parts.Scene.RemoteFrames.AdvanceLocked(fdt, this.Pets.View);
            _parts.Core.World.Entities.Target.DropIfLostLocked();

            _parts.Hero.Movement.StepLocked(dt, moveDir, sprint);

            Vector2 pos = _parts.Core.World.Simulation!.Entities.GetTransform(_parts.Core.Avatar.Entity).Position;
            _parts.Scene.Surroundings.FollowLocked(pos);
            _parts.Core.Refusals.CheckAutoPickup(_parts.Scene.Pictures.Views, pos, _parts.Carried.Bag.Container, _parts.Core.GameData.Items);
            _parts.Core.Feedback.TrimLocked();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposedFlag, 1) != 0)
        {
            return;
        }

        _parts.Core.Avatar.CharacterId = Guid.Empty;
        await _parts.Core.Lifetime.CancelAsync().ConfigureAwait(false);

        await _connection.ShutDownAsync(this.ForgetWorld).ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
        _parts.Scene.ChunkFetch.Dispose();
        _parts.Core.Lifetime.Dispose();
    }

    // Runs while nothing can use the closed links.
    private void ForgetWorld()
    {
        _parts.Core.ClearWorldState();
        _parts.Core.GameData.Config.DiscardPendingManifest();
        _parts.Core.GameData.ModAssets.DiscardPendingManifest();
    }

}

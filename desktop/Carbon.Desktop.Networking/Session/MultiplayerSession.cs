// Copyright (c) 2026 PPN Systems. All rights reserved.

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
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.Auction;
using Carbon.Desktop.Abstractions.Chat;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Events;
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
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Duels;
using Carbon.Desktop.Abstractions.World.GuildWars;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Abstractions.World.PlayerTrade;
using Carbon.Desktop.Abstractions.World.Repair;
using Carbon.Desktop.Abstractions.World.Smelting;
using Carbon.Desktop.Abstractions.World.Storage;
using Carbon.Desktop.Abstractions.World.Trading;
using Carbon.Desktop.Networking.Achievements;
using Carbon.Desktop.Networking.Auction;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Chat;
using Carbon.Desktop.Networking.Codex;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Crafting;
using Carbon.Desktop.Networking.Duels;
using Carbon.Desktop.Networking.GuildWars;
using Carbon.Desktop.Networking.Identity;
using Carbon.Desktop.Networking.Mail;
using Carbon.Desktop.Networking.Parties;
using Carbon.Desktop.Networking.Pets;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Smelting;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Networking.World;
using Carbon.Items.Catalog;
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
public sealed partial class MultiplayerSession : IWorldSession, IWorldInboxSink
{
    private readonly DesktopOptions _options;
    private readonly GameConfigSession _gameData;
    private readonly SessionFeedback _feedback;
    private readonly RefusalNotices _refusals;
    private readonly LocalAvatar _avatar;
    private readonly SignInAttempt _signInAttempt;
    private readonly ProfileNameCheck _nameCheck;
    private readonly RememberTokens _tokens;
    private readonly CharacterRoster _roster;
    private readonly ServerClock _clock = new();
    private readonly TraderSession _trading;
    private readonly DeathSession _death;
    private readonly FishingSession _fishing;
    private readonly TreasureSession _treasure;
    private readonly DefenceSession _defence;
    private readonly FarmingSession _farming;
    private readonly QuestSession _quests;
    private readonly SeasonSession _season;
    private readonly LightningSession _lightning;
    private readonly RepairSession _repair;
    private readonly FurnaceSession _furnace;
    private readonly AuctionSession _auction;
    private readonly MailSession _mail;
    private readonly ChestSession _chest;
    private readonly BountySession _bounties;
    private readonly CodexSession _codex = new();
    private readonly PlayerTradeSession _playerTrade;
    private readonly DuelSession _duels;
    private readonly GuildWarSession _guildWars;
    private readonly Bosses.WorldBossSession _worldBoss;
    private readonly PartySession _party;
    private readonly PetSession _pets;

    private readonly ChatSession _chat;
    private readonly SocialSession _social;
    private readonly AchievementSession _achievements;
    private readonly GameplayCommandSender _commands;
    private readonly TowerSession _tower;
    private readonly RiftSession _rift;
    private readonly TravelSession _travel;
    private readonly LocalPlayerState _local = new();
    private readonly ActionSession _actions;
    private readonly GrowthSession _growth;
    private readonly EnvironmentSession _sky;
    private readonly LocalStatsSession _stats;
    private readonly LocalActionState _action = new();
    private readonly OwnActs _ownActs;
    private readonly PendingCorrection _correction = new();
    private readonly RemoteFrameSession _remoteFrames;
    private readonly FramePictures _pictures;
    private readonly ZoneWorldSession _zone;
    private readonly ConstructionSession _construction;
    private readonly RoomComfort _comfort;
    private readonly BuildingRequests _buildingRequests;
    private readonly LocomotionSession _locomotion;
    private readonly StationSession _stations;
    private readonly ForgeSession _forge;
    private readonly ForgeResults _forgeResults;
    private readonly LuckyWheelSession _luckyWheel;
    private readonly StatusEffectState _statusEffects = new();
    private readonly InventorySession _inventory;
    private readonly InventoryBag _bag;
    private readonly InventoryGainTracker _gains;
    private readonly InventoryFilling _filling;
    private readonly InventoryRequests _bagRequests;
    private readonly MovementSession _movement;
    private readonly WorldEntry _entry;
    private readonly WorldArrival _arrival;
    private readonly WorldJourney _journey;
    private readonly CancellationTokenSource _disposeCts = new();

    internal ReplicatedWorld ReplicatedWorld => _world;

    private readonly ServerConnection _connection;

    /// <summary>Gets the connection (tests and tools).</summary>
    internal ServerConnection Connection => _connection;
    private readonly Action _onConnectionLost;
    private readonly Func<Task> _reconnect;
    private readonly ReplicatedWorld _world = new();
    private readonly SessionFeatures _features;
    private readonly SessionPartings _partings;
    private int _disposedFlag;

    /// <inheritdoc/>
    public IFishingSession Fishing => _fishing;

    /// <inheritdoc/>
    public IFarmingSession Farming => _farming;

    /// <inheritdoc/>
    public ITreasureSession Treasure => _treasure;

    /// <inheritdoc/>
    public IDefenceSession Defence => _defence;

    /// <inheritdoc/>
    public ILightningSession Lightning => _lightning;

    /// <inheritdoc/>
    public IWorldBossSession WorldBoss => _worldBoss;

    /// <inheritdoc/>
    public IDeathSession Death => _death;

    /// <inheritdoc/>
    public IQuestSession Quests => _quests;

    /// <inheritdoc/>
    public ISeasonSession Season => _season;

    /// <inheritdoc/>
    public IPetSession Pets => _pets;

    /// <inheritdoc/>
    public ICodexSession Codex => _codex;

    /// <inheritdoc/>
    public IBountySession Bounties => _bounties;

    /// <inheritdoc/>
    public IAchievementSession Achievements => _achievements;

    /// <inheritdoc/>
    public ITraderSession Trading => _trading;

    /// <inheritdoc/>
    public IRepairSession Repair => _repair;

    /// <inheritdoc/>
    public IFurnaceSession Smelting => _furnace;

    /// <inheritdoc/>
    public IAuctionSession Auction => _auction;

    /// <inheritdoc/>
    public IMailSession Mail => _mail;

    /// <inheritdoc/>
    public IChestSession Storage => _chest;

    /// <inheritdoc/>
    public IPlayerTradeSession PlayerTrade => _playerTrade;

    /// <inheritdoc/>
    public IDuelSession Duels => _duels;

    /// <inheritdoc/>
    public IGuildWarSession GuildWars => _guildWars;

    /// <inheritdoc/>
    public IPartySession Parties => _party;

    /// <inheritdoc/>
    public IChatSession Chat => _chat;

    /// <inheritdoc/>
    public ISocialSession Social => _social;

    /// <inheritdoc/>
    public string GetGuildTag(string playerName) => _social.GetGuildTag(playerName);

    /// <summary>
    /// Initializes a new instance of the <see cref="MultiplayerSession"/> class.
    /// </summary>
    /// <param name="options">Client runtime options.</param>
    /// <param name="time">The clock of the connection's waits and deadlines; the machine's when omitted.</param>
    public MultiplayerSession(DesktopOptions options, TimeProvider? time = null)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _connection = new ServerConnection(
            options.ServerPublicKeyHex,
            (tcp, subscriptions) => _features!.Subscribe(tcp, subscriptions),
            (udp, subscriptions) => _features!.SubscribeDatagrams(udp, subscriptions),
            notice => _feedback!.Notify(notice),
            time ?? TimeProvider.System,
            _disposeCts.Token);
        _onConnectionLost = this.OnConnectionLost;
        _gameData = new GameConfigSession(options, _connection, catalog => _features!.OnConfigApplied(catalog));
        _feedback = new SessionFeedback(_world.Gate);
        _refusals = new RefusalNotices(_feedback.Notify, static () => Environment.TickCount64);
        _avatar = new LocalAvatar(_world);
        _signInAttempt = new SignInAttempt(_connection, this.ClearWorldState);
        _nameCheck = new ProfileNameCheck(_connection, this.ClearWorldState);
        _tokens = new RememberTokens(_connection, this.ClearWorldState);
        _roster = new CharacterRoster(_connection, look => _local.Growth.Look = look, options.CharacterName);
        PacketOutbox outbox = new(() => _connection.Tcp, () => this.IsReady);
        _trading = new TraderSession(outbox, text => { _feedback.Notify(HudNotice.Info(text)); });
        TcpSession? Tcp() => _connection.Tcp;
        FishingRequests fishing = new(Tcp);
        _fishing = new FishingSession(
            fishing.CastAsync,
            fishing.ReelAsync,
            _refusals.OnFishing,
            () =>
            {
                ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
                this.CopyInventorySlots(bag);
                return bag;
            },
            id => _gameData.Items.Rules.GetMaxStackSize(id));
        void Answer(string key) => _feedback.Notify(HudNotice.Info(GameText.Get(key)));
        _treasure = new TreasureSession(Tcp, Answer, ActHere);
        _defence = new DefenceSession((phase, seconds) => _feedback.Notify(DefenceSession.NoticeFor(phase, seconds)));
        _death = new DeathSession(new RespawnRequests(Tcp, _feedback).SendAsync, this.ResolveMonsterNameKey, () => this.IsReady && _connection.IsConnected);
        void ActAtTile(PlayerAct act, int tileX, int tileY) => _ownActs!.BeginAtTile(act, tileX, tileY);
        void ActHere(PlayerAct act) => _ownActs!.Begin(act);
        void MendHere(PlayerAct act) => _ownActs!.Begin(act, mends: true);
        _farming = new FarmingSession(outbox, _feedback, ActAtTile);
        _quests = new QuestSession(outbox, _gameData.Quests, _gameData.Npcs, _feedback, _world, _avatar);
        _season = new SeasonSession(Tcp, _gameData.Items);
        _repair = new RepairSession(outbox, text => { _feedback.Notify(HudNotice.Info(text)); }, MendHere);
        _playerTrade = new PlayerTradeSession(outbox);
        _duels = new DuelSession(outbox);
        _guildWars = new GuildWarSession(outbox);
        _worldBoss = new Bosses.WorldBossSession(this.ResolveMonsterNameKey);
        _party = new PartySession(outbox);
        _pets = new PetSession(outbox);
        _furnace = new FurnaceSession(outbox, ActAtTile);
        _auction = new AuctionSession(outbox);
        _mail = new MailSession(outbox);
        _chest = new ChestSession(outbox, ActAtTile);
        _bounties = new BountySession(outbox, new BountyClock(_clock, () => this.IsReady && _connection.IsConnected));
        _chat = new ChatSession(outbox);
        _achievements = new AchievementSession(outbox, _gameData.Achievements);
        _social = new SocialSession(outbox, () => ActHere(PlayerAct.Reach), _achievements.GetTitle);
        _commands = new GameplayCommandSender(_connection.Sender);
        _bag = new InventoryBag(_world);
        _gains = new InventoryGainTracker(_bag, _gameData.Items, _gameData.Foods, () => _avatar.PositionLocked, _feedback);
        _filling = new InventoryFilling(_bag, _gains, outbox);
        _inventory = new InventorySession(_bag, _filling, _gains, _gameData.Items, _avatar, _feedback);
        ItemRequestNumbers itemNumbers = new();
        _bagRequests = new InventoryRequests(_bag, _gameData.Items, _local.Growth, outbox, _commands, itemNumbers, _feedback);
        _ownActs = new OwnActs(_world, _avatar, _action, _bag, _gameData.Items, _gameData.Foods);
        _locomotion = new LocomotionSession(
            _world, _avatar, _local, _gameData.Items, _bag, _statusEffects, _feedback,
            () => _death.View is not null,
            () => _duels.Current is { Phase: DuelPhase.Countdown or DuelPhase.Fighting });
        _movement = new MovementSession(
            _world, _avatar, _local, _action, _correction, _statusEffects, _locomotion, _bag, _gameData, _commands,
            () => _connection.IsConnected);
        _pictures = new FramePictures(_world, _clock, _avatar);
        RemoteEntitySession remotes = new(_world, _avatar, _local, _clock, _correction, _pictures, new SpawnedFigures(_gameData.EntityNames, _gameData.Npcs));
        _remoteFrames = new RemoteFrameSession(_world, _avatar, _action);
        OtherActsSession otherActs = new(
            _world, _avatar, _gameData.Items, _gameData.Skills, _clock, _feedback,
            (position, firework) => _season.AddFirework(position, firework));
        OwnBlows ownBlows = new(_local.Vitals, _action, _feedback, () =>
        {
            if (_bounties.Board.HasActiveContract)
            {
                _ = _bounties.TryQuery();
            }
        });
        CombatHitSession blows = new(_world, _avatar, _clock, _pictures, _statusEffects, _feedback, ownBlows);
        _construction = new ConstructionSession(_world, _avatar, _gameData.Structures, () => _pictures.Views);
        _zone = new ZoneWorldSession(
            _world, _avatar, _clock, _gameData.Structures, _gameData.Items, _bag, _locomotion, _construction, _connection, _feedback,
            _farming.Plots, _disposeCts.Token);
        _comfort = new RoomComfort(_world, _avatar, _gameData.Structures);
        PlacementChecks placementChecks = new(
            _world, _gameData.Structures, _gameData.Items, _bag, _local.Growth, _construction, () => _worldBoss.View);
        _buildingRequests = new BuildingRequests(
            _world, placementChecks, outbox, _commands, _ownActs, _feedback, new BuildPermissionRequest(_feedback));
        _sky = new EnvironmentSession(_clock, _world.Gate, _farming, () => this.IsReady && _connection.IsConnected);
        _stats = new LocalStatsSession(_world, _avatar, _local, _gameData.Items, _bag, _locomotion, _feedback);
        _actions = new ActionSession(
            _world, _avatar, _local, _gameData.Items, _gameData.Foods, _gameData.Skills, _bag, _locomotion, _statusEffects, _world.Entities.Target, _action, _ownActs, _fishing,
            outbox, _commands, _feedback, () => this.BuildReachTiles);
        _growth = new GrowthSession(_world, _local, _gameData.Progression, _bag, _gameData.Items, outbox, _commands, _feedback);
        _stations = new StationSession(_world, _avatar, _gameData.Items, _gameData.Npcs);
        ForgeNotices forgeNotices = new(_avatar, _gameData.Items, _gains, _feedback);
        _forgeResults = new ForgeResults(_bag, forgeNotices);
        _forge = new ForgeSession(
            outbox,
            new AnvilChecks(_gameData.Items, _bag, _local.Purse, _feedback),
            new AnvilRequests(outbox, _forgeResults, forgeNotices, itemNumbers, ActHere),
            _forgeResults);
        _luckyWheel = new LuckyWheelSession(() => _connection.Tcp, _world, _avatar, _gameData.Items, itemNumbers);
        _tower = new TowerSession(() => outbox.Ready, reason => _feedback.Notify(TowerSession.NoticeFor(reason)));
        _rift = new RiftSession(() => outbox.Ready);
        _travel = new TravelSession(() => outbox.Ready, () => _world.Id, _feedback.Notify, ActAtTile);
        StatusEffectSession statusEffects = new(_statusEffects, _movement, _world.Gate);
        _partings = new SessionPartings(_world.Gate);
        _arrival = new WorldArrival(_world, _avatar, _local, _clock, _zone, _movement, _bag);
        _journey = new WorldJourney(_world, _avatar, _clock, _zone, _partings);
        _entry = new WorldEntry(_connection, _gameData, _partings, _arrival, _filling, _bounties, _roster);
        HeroRejoin hero = new(() => _avatar.IsReady && _avatar.CharacterId != Guid.Empty, _entry.RejoinAsync);
        _reconnect = () => _connection.Reconnect.RunAsync(hero);
        _lightning = new LightningSession(TimeProvider.System, _clock);

        // Every feature once. Where two take the same packet the earlier one is called first: chat, achievements,
        // bounties and then the entry elsewhere all take SystemNotice. The config and mod assets come before everything.
        _features = new SessionFeatures(
            _gameData, _refusals, remotes, _remoteFrames, otherActs, blows, _inventory, _stats, statusEffects, _locomotion, _actions, _forge,
            _luckyWheel, _zone, _construction, _journey, _sky,
            _chat, _achievements, _bounties, new EnteredElsewhereSession(_connection), _social, _mail, _auction, _trading, _furnace, _chest, _codex, _playerTrade, _duels,
            _guildWars, _party, _pets, _death, _fishing, _farming, _quests, _treasure, _worldBoss, _season, _tower, _rift, _travel,
            _defence, _lightning);
        this.ListPartings(statusEffects);
    }

    // Who forgets when: one line each, the features in their order and then what no feature keeps. SessionPartings says
    // how a parting runs them. What a way in or out leaves standing has no line for it.
    private void ListPartings(StatusEffectSession statusEffects)
    {
        const Partings Gone = Partings.LinkLost | Partings.SignOut;
        const Partings Zone = Gone | Partings.Journey;

        _ = _partings
            .Free(nameof(GameConfigSession), Partings.SignOut, _gameData.ModAssets.ClearSessionAssets)
            .Free(nameof(StatusEffectSession), Gone | Partings.Entry, statusEffects.Clear)
            .Free(nameof(LocomotionSession), Gone, _locomotion.ForgetOxygen)
            .Free(nameof(ActionSession), Gone | Partings.Entry, _actions.Forget)
            .Free(nameof(ForgeSession), Gone | Partings.Entry, _forgeResults.Forget)
            .Free(nameof(LuckyWheelSession), Gone | Partings.Entry, _luckyWheel.Forget)
            .Free(nameof(EnvironmentSession), Gone, _sky.Forget)
            .Free(nameof(ChatSession), Partings.SignOut, _chat.Reset)
            .Free(nameof(AchievementSession), Gone | Partings.Entry | Partings.Return, _achievements.Reset)
            .Free(nameof(BountySession), Gone, _bounties.Reset)
            .Free(nameof(SocialSession), Gone, _social.Reset)
            .Free("openMail", Partings.LinkLost, _mail.Close) // the unread count is polled again
            .Free(nameof(MailSession), Partings.SignOut, _mail.Reset)
            .Free(nameof(AuctionSession), Gone, _auction.Close)
            .Free(nameof(TraderSession), Gone, _trading.Reset)
            .Free(nameof(FurnaceSession), Gone, _furnace.Close)
            .Free(nameof(ChestSession), Gone, _chest.Reset)
            .Free(nameof(ChestSession), Partings.Arrival, _chest.Close)
            .Free(nameof(ChestSession), Partings.Arrival, _chest.ForgetWatch)
            .Free(nameof(CodexSession), Gone, _codex.Reset)
            .Free(nameof(PlayerTradeSession), Gone, _playerTrade.Reset)
            .Free(nameof(DuelSession), Gone, _duels.Reset)
            .Free(nameof(GuildWarSession), Gone, _guildWars.Reset)
            .Free(nameof(PartySession), Gone, _party.Reset)
            .Free("partyPings", Partings.Journey, _party.ClearPings)
            .Free(nameof(PetSession), Gone, _pets.Reset)
            .Free(nameof(DeathSession), Zone, _death.Reset)
            .Free(nameof(FishingSession), Zone, _fishing.Reset)
            .Free(nameof(FarmingSession), Zone, _farming.Reset)
            .Free(nameof(QuestSession), Gone, _quests.Reset)
            .Free(nameof(TreasureSession), Zone, _treasure.Reset)
            .Free(nameof(Bosses.WorldBossSession), Zone, _worldBoss.Reset)
            .Free(nameof(SeasonSession), Zone, _season.Reset)
            .Free(nameof(TowerSession), Gone, _tower.Reset)
            .Free(nameof(TowerSession), Partings.Journey, (in to) => _tower.LeaveArenaUnlessTo(to.WorldId))
            .Free(nameof(RiftSession), Gone, _rift.Reset)
            .Free(nameof(TravelSession), Gone, _travel.Reset)
            .Free(nameof(DefenceSession), Zone, _defence.Reset)
            .Free(nameof(LightningSession), Zone, _lightning.Reset)
            .Locked("queuedEvents", Partings.SignOut, _world.DiscardPending)
            .Locked("generation", Partings.SignOut, () => _ = _world.AdvanceGeneration())
            .Locked("figures", Gone | Partings.Entry | Partings.Return | Partings.Journey, _world.Entities.ForgetEverybody)
            .Locked("purse", Partings.Entry, _local.Purse.Empty)
            .Locked("walletNumber", Partings.Return, _local.Purse.ForgetNumber)
            .Locked("needs", Partings.Entry | Partings.Return, _local.Needs.Reset)
            .Locked("zone", Partings.SignOut, _zone.ResetLocked)
            .Locked("drawn", Partings.SignOut | Partings.Entry | Partings.Journey, _feedback.ForgetDrawnLocked)
            .Locked("notices", Partings.SignOut | Partings.Entry, _feedback.ForgetNoticesLocked)
            .Locked("changedChunks", Partings.SignOut | Partings.Arrival | Partings.Answer, _world.Changed.Clear)
            .Locked("chunkRequests", Partings.Arrival | Partings.Answer, _zone.ResetRequests)
            .Locked("bag", Partings.SignOut | Partings.Entry, _filling.ForgetLocked)
            .Locked("prediction", Partings.SignOut, _movement.ResetLocked)
            .Locked("world", Partings.SignOut, _world.LeaveLocked)
            .Locked("construction", Partings.SignOut, _construction.ClearLocked)
            .Locked("comfort", Partings.SignOut, _comfort.ForgetLocked)
            .Locked("ownFigure", Partings.SignOut, () =>
            {
                _avatar.LeaveWorldLocked();
                _avatar.VisualOffset = Vector2.Zero;
            })
            .Locked("correction", Partings.SignOut | Partings.Arrival | Partings.Entry | Partings.Return, _correction.Discard)
            .Locked("facing", Partings.Entry, () => _action.Facing = new Vector2(0f, 1f))
            .Locked("waits", Partings.Entry | Partings.Return, _local.Waits.Forget)
            .Locked("stamina", Partings.SignOut, () => _locomotion.Stamina.Reset(100f))
            .Locked("hero", Partings.SignOut, _local.Reset)
            .Locked("earlierSky", Partings.Arrival, (in to) => _sky.DropOlderThan(to.ServerTick));
    }

    /// <summary>Gets the way into a world (tests).</summary>
    internal WorldEntry Entry => _entry;

    /// <summary>Gets who forgets when (tests).</summary>
    internal SessionPartings PartingList => _partings;

    /// <inheritdoc/>
    public ChunkWorld2D ChunkWorld =>
        _world.ChunkWorld ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public WorldSimulation Simulation =>
        _world.Simulation ?? throw new InvalidOperationException("Multiplayer session has not completed EnterWorld.");

    /// <inheritdoc/>
    public Entity LocalPlayer => _avatar.Entity;

    /// <inheritdoc/>
    public Vector2 LocalPlayerInterpolatedPosition => _avatar.Position;

    /// <inheritdoc/>
    public float LocalPlayerJumpHeight => _avatar.JumpHeight;

    /// <inheritdoc/>
    public bool IsReady => _avatar.IsReady;

    /// <inheritdoc/>
    public string ActiveCharacterName => _avatar.CharacterName;

    /// <inheritdoc/>
    public Guid ActiveCharacterId => _avatar.CharacterId;

    /// <inheritdoc/>
    public IReadOnlyList<RemoteEntityView> RemoteEntities => _pictures.Views;

    /// <inheritdoc/>
    public int CopyDyingMonstersTo(Span<DyingMonsterView> destination) => _pictures.CopyDyingMonstersTo(destination);

    /// <inheritdoc/>
    public void SetLockedTarget(ulong networkId) => _world.Entities.Target.Choose(networkId);

    /// <inheritdoc/>
    public bool CycleNearestHostileTarget(float maxRange = 340f) =>
        _avatar.IsReady && _world.Entities.Target.ChooseNextHostile(_avatar.Position, maxRange);

    /// <inheritdoc/>
    public float LocalPlayerHealth => _local.Vitals.Health;

    /// <inheritdoc/>
    public float LocalPlayerMaxHealth => _local.Vitals.MaxHealth;

    /// <inheritdoc/>
    public ulong LocalPlayerPower => _local.Vitals.Power;

    /// <inheritdoc/>
    public ulong LocalPlayerPotential => _local.Vitals.Potential;

    /// <inheritdoc/>
    public float LocalPlayerMana => _local.Vitals.Mana;

    /// <inheritdoc/>
    public float LocalPlayerMaxMana => _local.Vitals.MaxMana;

    /// <inheritdoc/>
    public float LocalPlayerStamina => _locomotion.Stamina.Current;

    /// <inheritdoc/>
    public float LocalPlayerMaxStamina => _local.Vitals.MaxStamina;

    /// <inheritdoc/>
    public long LocalPlayerGold => _local.Purse.Gold;

    /// <inheritdoc/>
    public long LocalPlayerDiamonds => _local.Purse.Diamonds;

    /// <inheritdoc/>
    public float LocalPlayerFood => _local.Needs.Food;

    /// <inheritdoc/>
    public float LocalPlayerMaxFood => _local.Needs.MaxFood;

    /// <inheritdoc/>
    public byte LocalPlayerHungerState => _local.Needs.HungerState;

    /// <inheritdoc/>
    public bool LocalPlayerFoodPoisoned => _local.Needs.FoodPoisoned;

    /// <inheritdoc/>
    public float LocalPlayerEatProgress => _local.Needs.EatProgress;

    /// <inheritdoc/>
    public float LocalPlayerRest => _local.Needs.Rest;

    /// <inheritdoc/>
    public float LocalPlayerMaxRest => _local.Needs.MaxRest;

    /// <inheritdoc/>
    public byte LocalPlayerRestState => _local.Needs.RestState;

    /// <inheritdoc/>
    public RestMode LocalPlayerRestMode => _local.Needs.RestMode;

    /// <inheritdoc/>
    public HeroArchetypeClass LocalPlayerClass => _local.Growth.Class;

    /// <inheritdoc/>
    public CharacterTraits LocalCharacterTraits => _local.Growth.Traits;

    /// <inheritdoc/>
    public bool IsCreativeBuildMode => _local.Growth.IsCreative;

    /// <inheritdoc/>
    public CharacterSkillMask LocalUnlockedSkillMask
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.Progression.UnlockedSkillMask;
            }
        }
    }

    /// <inheritdoc/>
    public float GetSkillCooldown(ushort skillId)
    {
        lock (_world.Gate)
        {
            return _local.Waits.Cooldowns.TryGetValue(skillId, out float cd) ? cd : 0f;
        }
    }

    /// <inheritdoc/>
    public float SkillActionLockRemaining
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Waits.LockRemaining;
            }
        }
    }

    /// <inheritdoc/>
    public float SkillActionLockDuration
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Waits.LockDuration;
            }
        }
    }

    /// <inheritdoc/>
    public ushort LocalTrainingSkillId
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.TrainingSkillId;
            }
        }
    }

    /// <inheritdoc/>
    public byte LocalTrainingTargetRank
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.TrainingTargetRank;
            }
        }
    }

    /// <inheritdoc/>
    public long LocalTrainingFinishUtcMs
    {
        get
        {
            lock (_world.Gate)
            {
                return _local.Growth.TrainingFinishUtcMs;
            }
        }
    }

    /// <inheritdoc/>
    public uint GetAttributePoints(PrimaryAttributeId attribute)
    {
        lock (_world.Gate)
        {
            return _local.Growth.Progression.GetAttribute(attribute);
        }
    }

    /// <inheritdoc/>
    public byte GetSkillRank(ushort skillId)
    {
        lock (_world.Gate)
        {
            return _local.Growth.Progression.GetSkillRank(skillId);
        }
    }

    /// <inheritdoc/>
    public ushort LocalPlayerRaceId => _local.Growth.RaceId;

    /// <inheritdoc/>
    public void CopyEquippedSkillSlots(Span<ushort> destination)
    {
        lock (_world.Gate)
        {
            _local.Growth.Progression.CopyEquippedSkills(destination);
        }
    }

    /// <inheritdoc/>
    public byte SelectedHotbarSlot => _bag.SelectedSlot;

    /// <inheritdoc/>
    public InventoryContainer Inventory => _bag.Container;

    /// <inheritdoc/>
    public ItemSlot GetInventorySlot(int slotIndex) => _bag.GetSlot(slotIndex);

    /// <inheritdoc/>
    public bool IsInventoryLoaded => _bag.HasArrived;

    /// <inheritdoc/>
    public void CopyInventorySlots(Span<ItemSlot> destination) => _bag.CopySlots(destination);

    /// <inheritdoc/>
    public int CountInStorage(uint itemId) => _chest.CountInStorage(itemId);

    /// <inheritdoc/>
    public int StorageRevision => _chest.StorageRevision;

    /// <inheritdoc/>
    public Vector2 LastAttackDirection => _action.AimDirection;

    /// <inheritdoc/>
    public float AttackSwingTimer => _action.SwingTimer;

    /// <inheritdoc/>
    public Vector2 LocalFacingDirection => _action.Facing;

    /// <inheritdoc/>
    public float LocalHitFlashTimer => _action.HitFlashTimer;

    /// <inheritdoc/>
    public IReadOnlyList<LocalStatusEffect> LocalStatusEffects => _statusEffects.Effects;

    /// <inheritdoc/>
    public float LocalDamageVignetteTimer => _action.VignetteTimer;

    /// <inheritdoc/>
    public StatusEffectCatalog StatusEffectDefinitions => _statusEffects.Definitions;

    /// <inheritdoc/>
    public IReadOnlyList<string> MonsterIds => _gameData.EntityNames.MonsterIds;

    /// <inheritdoc/>
    public string? ResolveMonsterNameKey(ushort archetypeId) => _gameData.EntityNames.Resolve(EntityKind.Monster, archetypeId, LootCurrency.None, null);

    /// <inheritdoc/>
    public ActionState CurrentAction => _action.Action;

    /// <inheritdoc/>
    public ulong LockedTargetNetworkId => _world.Entities.Target.NetworkId;

    /// <inheritdoc/>
    public IForgeSession Forge => _forge;

    /// <inheritdoc/>
    public ILuckyWheelSession LuckyWheel => _luckyWheel;

    /// <inheritdoc/>
    public IRiftSession Rift => _rift;

    /// <inheritdoc/>
    public ITowerSession Tower => _tower;

    /// <inheritdoc/>
    public ITravelSession Travel => _travel;

    /// <inheritdoc/>
    public bool LocalPlayerStaminaExhausted => _locomotion.Stamina.IsExhausted;

    /// <inheritdoc/>
    public float LocalPlayerStaminaFlash => _locomotion.Stamina.Flash;

    /// <inheritdoc/>
    public WaterView LocalWater => _locomotion.Water;

    /// <inheritdoc/>
    public bool IsNearForgeStation(float maxDistance = StationReach.NpcPx) => _stations.IsNearForgeStation(maxDistance);

    /// <inheritdoc/>
    public int GetRepairStationTier(RepairVenue venue) => _stations.GetRepairStationTier(venue);

    /// <inheritdoc/>
    public bool IsConnected => _connection.IsConnected;

    /// <summary>Gets a value indicating whether the session has authenticated an account.</summary>
    internal bool IsAuthenticated => _connection.IsAuthenticated;

    /// <summary>Gets a value indicating whether the authenticated UDP fast channel is connected.</summary>
    internal bool IsUdpActive => _connection.IsUdpActive;

    /// <inheritdoc/>
    public ChunkWorld2D? TryGetChunkWorld()
    {
        lock (_world.Gate)
        {
            return _world.ChunkWorld is not null && _world.Simulation is not null && _world.Simulation.Entities.IsAlive(_avatar.Entity)
                ? _world.ChunkWorld
                : null;
        }
    }

    /// <inheritdoc/>
    public CharacterLook LocalPlayerLook => _local.Growth.Look;

    /// <summary>Gets the localized, player-facing connection state; never a transport name.</summary>
    internal string ConnectionLabel =>
        GameText.Get(
            this.LinkState == SessionLinkState.Reconnecting ? "net.status_reconnecting"
            : this.IsConnected ? "net.status_online"
            : "net.status_offline");

    /// <inheritdoc/>
    public SessionLinkState LinkState => _connection.LinkState;

    /// <inheritdoc/>
    public ulong WorldSeed => _world.Seed;

    /// <inheritdoc/>
    public string WorldId => _world.Id;

    /// <inheritdoc/>
    public IReadOnlyList<string> KnownWorldIds => _gameData.KnownWorldIds;

    /// <inheritdoc/>
    public WorldKind WorldKind => _world.Kind;

    /// <summary>Gets the active terrain generator key (ADR-050).</summary>
    public string GeneratorKind => _world.GeneratorKind;

    /// <inheritdoc/>
    public float? AuthoritativeTimeHour => _sky.AuthoritativeTimeHour;

    /// <inheritdoc/>
    public bool? AuthoritativeIsNight => _sky.AuthoritativeIsNight;

    /// <inheritdoc/>
    public WeatherKind? AuthoritativeWeather => _sky.AuthoritativeWeather;

    /// <inheritdoc/>
    public float? AuthoritativeRainIntensity => _sky.AuthoritativeRainIntensity;

    /// <inheritdoc/>
    public int? AuthoritativeDayNumber => _sky.AuthoritativeDayNumber;

    /// <inheritdoc/>
    public MoonPhase? AuthoritativeMoonPhase => _sky.AuthoritativeMoonPhase;

    /// <inheritdoc/>
    public NightEventKind AuthoritativeNightEvent => _sky.AuthoritativeNightEvent;

    /// <inheritdoc/>
    public NightEventPhase AuthoritativeNightEventPhase => _sky.AuthoritativeNightEventPhase;

    /// <inheritdoc/>
    public NpcCapabilities GetNpcCapabilities(ushort archetypeId) => _gameData.Npcs.Current.GetSpec(archetypeId).Capabilities;

    /// <inheritdoc/>
    public byte GetZoneTier(int tileX, int tileY) => Carbon.Maps.Generators.WorldProgression.GetZoneTier(this.WorldSeed, tileX, tileY);

    /// <inheritdoc/>
    public void DrainCombatEvents(List<CombatFeedbackEvent> destination) => _feedback.DrainCombat(destination);

    /// <inheritdoc/>
    public void DrainVfxEvents(List<WorldVfxEvent> destination) => _feedback.DrainVfx(destination);

    /// <inheritdoc/>
    public void DrainItemBreakEvents(List<ItemBreakEvent> destination) => _feedback.DrainItemBreaks(destination);

    /// <inheritdoc/>
    public void DrainStrikeImpactEvents(List<StrikeImpactEvent> destination) => _feedback.DrainStrikeImpacts(destination);

    /// <inheritdoc/>
    public void DrainPropImpactEvents(List<PropImpactEvent> destination) => _feedback.DrainPropImpacts(destination);

    /// <inheritdoc/>
    public void DrainHudNotifications(List<HudNotice> destination) => _feedback.DrainNotices(destination);

    /// <summary>Applies queued network world mutations on the calling (main) thread, under the world lock.</summary>
    private void DrainWorldInbox()
    {
        _world.Drain(this);
        _zone.RequestChangedStructureChunks();
    }

    private void StepConnection()
    {
        if (this.IsReady)
        {
            _connection.Step(_avatar.CharacterId != Guid.Empty, _onConnectionLost, _reconnect);
        }
    }

    private void OnConnectionLost()
    {
        Departure lost = new(Partings.LinkLost);
        _partings.RunFree(in lost);
        lock (_world.Gate)
        {
            _partings.RunLocked(in lost);
            _feedback.Notices.Add(HudNotice.Error(GameText.Get("net.connection_lost")));
        }
    }

    void IWorldInboxSink.RebuildWorldForRejoin(in WorldInboxEvent evt) => _arrival.RebuildWorldForRejoin(in evt);

    void IWorldInboxSink.ApplyZoneTransfer(in WorldInboxEvent evt) => _journey.ApplyZoneTransfer(in evt);

    /// <summary>Gets the class of one feature, for tests and the capture tool.</summary>
    internal T Feature<T>()
        where T : SessionFeature => _features.Get<T>();

    /// <summary>Gets what waits for the frame to show it (tests).</summary>
    internal SessionFeedback Feedback => _feedback;

    /// <inheritdoc/>
    public void Update(double dt, Vector2 moveDir, bool sprint, bool jump = false)
    {
        if (!this.IsReady)
        {
            return;
        }

        _movement.QueueJump(jump);
        this.DrainWorldInbox();

        float fdt = (float)dt;
        this.StepConnection();

        _statusEffects.Tick(fdt);

        lock (_world.Gate)
        {
            _action.TickTimers(fdt);
            _forgeResults.TickLocked(fdt);
            _action.TickAction(fdt, _world.Simulation is { } running && running.Entities.HasVelocity(_avatar.Entity) &&
                ActorGait.IsDrawnWalking(running.Entities.GetVelocity(_avatar.Entity).Linear));
            _bag.AgeLocked(fdt);
            _gains.StepLocked(fdt);
            _local.Waits.Tick(fdt);
            _remoteFrames.AdvanceLocked(fdt);
            _world.Entities.Target.DropIfLostLocked();

            _movement.StepLocked(dt, moveDir, sprint);

            Vector2 pos = _world.Simulation!.Entities.GetTransform(_avatar.Entity).Position;
            _zone.FollowLocked(pos);
            _refusals.CheckAutoPickup(_pictures.Views, pos, _bag.Container, _gameData.Items);
            _feedback.TrimLocked();
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposedFlag, 1) != 0)
        {
            return;
        }

        _avatar.CharacterId = Guid.Empty;
        await _disposeCts.CancelAsync().ConfigureAwait(false);

        await _connection.ShutDownAsync(this.ForgetWorld).ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
        _zone.Dispose();
        _disposeCts.Dispose();
    }

    // Runs while nothing can use the closed links.
    private void ForgetWorld()
    {
        this.ClearWorldState();
        _gameData.Config.DiscardPendingManifest();
        _gameData.ModAssets.DiscardPendingManifest();
    }

    private void ClearWorldState() => _partings.Part(new Departure(Partings.SignOut));
}

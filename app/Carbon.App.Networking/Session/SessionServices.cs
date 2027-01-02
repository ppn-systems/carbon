// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Activities;
using Carbon.App.Networking.Configuration;
using Carbon.App.Networking.Core;
using Carbon.App.Networking.Core.Transport;
using Carbon.App.Networking.Economy;
using Carbon.App.Networking.Economy.Crafting;
using Carbon.App.Networking.Player.Activities;
using Carbon.App.Networking.Player.Combat;
using Carbon.App.Networking.Social;
using Carbon.App.Networking.World;
using Carbon.App.Networking.World.Lifecycle;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Worlds;
using Nalix.SDK.Transport;

namespace Carbon.App.Networking.Session;

/// <summary>The features of a session that are asked and answered on their own: each a class that owns what it keeps.</summary>
internal sealed class SessionServices
{
    public TraderSession Trading { get; }

    public FishingSession Fishing { get; }

    public TreasureSession Treasure { get; }

    public DefenceSession Defence { get; }

    public DeathSession Death { get; }

    public FarmingSession Farming { get; }

    public QuestSession Quests { get; }

    public SeasonSession Season { get; }

    public RepairSession Repair { get; }

    public PlayerTradeSession PlayerTrade { get; }

    public DuelSession Duels { get; }

    public GuildWarSession GuildWars { get; }

    public Activities.WorldBossSession WorldBoss { get; }

    public PartySession Party { get; }

    public PetSession Pets { get; }

    public FurnaceSession Smelting { get; }

    public AuctionSession Auction { get; }

    public MailSession Mail { get; }

    public ChestSession Chest { get; }

    public BountySession Bounties { get; }

    public CodexSession Codex { get; } = new();

    public ChatSession Chat { get; }

    public AchievementSession Achievements { get; }

    public SocialSession Social { get; }

    public TowerSession Tower { get; }

    public RiftSession Rift { get; }

    public TravelSession Travel { get; }

    public LightningSession Lightning { get; }

    public ChargeSession Charges { get; }

    /// <summary>Gets the warned blows on the ground.</summary>
    public HazardSessions Hazards { get; }

    public SessionServices(SessionCore core, SessionCarried carried)
    {
        ArgumentNullException.ThrowIfNull(core);
        ArgumentNullException.ThrowIfNull(carried);
        GameConfigSession data = core.GameData;
        PacketOutbox outbox = core.Outbox;
        SessionFeedback feedback = core.Feedback;
        TcpSession? Tcp() => core.Connection.Tcp;
        void Answer(string key) => feedback.Notify(HudNotice.Info(GameText.Get(key)));
        void Told(string text) => feedback.Notify(HudNotice.Info(text));
        void ActAtTile(PlayerAct act, int tileX, int tileY) => carried.Acts.BeginAtTile(act, tileX, tileY);
        void ActHere(PlayerAct act) => carried.Acts.Begin(act);
        void MendHere(PlayerAct act) => carried.Acts.Begin(act, mends: true);
        this.Trading = new TraderSession(outbox, Told);
        FishingRequests fishing = new(Tcp);
        this.Fishing = new FishingSession(
            fishing.CastAsync,
            fishing.ReelAsync,
            fishing.PlayAsync,
            core.Refusals.OnFishing,
            () =>
            {
                ItemSlot[] bag = new ItemSlot[PlayerInventoryLayout.TotalCapacity];
                carried.Bag.CopySlots(bag);
                return bag;
            },
            id => data.Items.Rules.GetMaxStackSize(id));
        this.Treasure = new TreasureSession(Tcp, Answer, ActHere);
        this.Defence = new DefenceSession(
            (phase, seconds) => feedback.Notify(DefenceSession.NoticeFor(phase, seconds)),
            () => (long)core.WorldTime.GetElapsedTime(0L).TotalMilliseconds);
        RiftSession rift = new(() => outbox.Ready);
        GuildWarSession guildWars = new(outbox);
        // A fall in a rift or on the warfield is no death: no PlayerDiedEvent tells of it.
        bool IsFelled() => rift.View.IsSelfDown ||
            (string.Equals(core.World.Id, WorldGeneratorKinds.Warfield, StringComparison.Ordinal) && guildWars.Current is { RespawnAt: not null });
        this.Death = new DeathSession(
            new RespawnRequests(Tcp, feedback).SendAsync, core.MonsterNameKey, core.IsInWorld, core.WorldTime, IsFelled);
        this.Farming = new FarmingSession(outbox, feedback, ActAtTile);
        this.Quests = new QuestSession(outbox, data.Quests, data.Npcs, feedback, core.World, core.Avatar);
        this.Season = new SeasonSession(Tcp, data.Items, core.WorldTime);
        this.Repair = new RepairSession(outbox, Told, MendHere);
        this.PlayerTrade = new PlayerTradeSession(outbox);
        this.Duels = new DuelSession(outbox);
        this.GuildWars = guildWars;
        this.WorldBoss = new Activities.WorldBossSession(core.MonsterNameKey);
        this.Party = new PartySession(outbox);
        this.Pets = new PetSession(outbox);
        this.Smelting = new FurnaceSession(outbox, ActAtTile, core.WorldTime);
        this.Auction = new AuctionSession(outbox);
        this.Mail = new MailSession(outbox);
        ChestSession chest = new(
            outbox,
            ActAtTile,
            (tileX, tileY) => core.World.ChunkWorld is { } world &&
                world.Buildings.TryGetStructure(tileX, tileY, out StructureTile structure) && structure.Type == StructureKind.SeaChest);
        core.Refusals.AskedSeaChest = () => chest.AskedSeaChest;
        this.Chest = chest;
        this.Bounties = new BountySession(outbox, new BountyClock(core.Clock, core.IsInWorld));
        this.Chat = new ChatSession(outbox);
        this.Achievements = new AchievementSession(outbox, data.Achievements);
        this.Social = new SocialSession(outbox, () => ActHere(PlayerAct.Reach), this.Achievements.GetTitle);
        this.Tower = new TowerSession(() => outbox.Ready, reason => feedback.Notify(TowerSession.NoticeFor(reason)));
        this.Rift = rift;
        this.Travel = new TravelSession(() => outbox.Ready, () => core.World.Id, feedback.Notify, ActAtTile);
        this.Lightning = new LightningSession(core.WorldTime, core.Clock);
        this.Charges = new ChargeSession(core.WorldTime, core.Clock);
        this.Hazards = new HazardSessions(this.Lightning, this.Charges);
    }
}

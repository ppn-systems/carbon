// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Achievements;
using Carbon.Desktop.Networking.Auction;
using Carbon.Desktop.Networking.Bounties;
using Carbon.Desktop.Networking.Chat;
using Carbon.Desktop.Networking.Codex;
using Carbon.Desktop.Networking.Commerce;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Core.Transport;
using Carbon.Desktop.Networking.Duels;
using Carbon.Desktop.Networking.GuildWars;
using Carbon.Desktop.Networking.Mail;
using Carbon.Desktop.Networking.Parties;
using Carbon.Desktop.Networking.Pets;
using Carbon.Desktop.Networking.Player.Activities;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.PlayerTrade;
using Carbon.Desktop.Networking.Smelting;
using Carbon.Desktop.Networking.Social;
using Carbon.Desktop.Networking.Storage;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Networking.World.Lifecycle;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Structures;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Session;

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

    public Bosses.WorldBossSession WorldBoss { get; }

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
        this.Death = new DeathSession(new RespawnRequests(Tcp, feedback).SendAsync, core.MonsterNameKey, core.IsInWorld, core.WorldTime);
        this.Farming = new FarmingSession(outbox, feedback, ActAtTile);
        this.Quests = new QuestSession(outbox, data.Quests, data.Npcs, feedback, core.World, core.Avatar);
        this.Season = new SeasonSession(Tcp, data.Items, core.WorldTime);
        this.Repair = new RepairSession(outbox, Told, MendHere);
        this.PlayerTrade = new PlayerTradeSession(outbox);
        this.Duels = new DuelSession(outbox);
        this.GuildWars = new GuildWarSession(outbox);
        this.WorldBoss = new Bosses.WorldBossSession(core.MonsterNameKey);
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
        this.Rift = new RiftSession(() => outbox.Ready);
        this.Travel = new TravelSession(() => outbox.Ready, () => core.World.Id, feedback.Notify, ActAtTile);
        this.Lightning = new LightningSession(core.WorldTime, core.Clock);
    }
}

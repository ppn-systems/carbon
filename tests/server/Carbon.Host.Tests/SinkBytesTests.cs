// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Carbon.Abstractions.Achievements;
using Carbon.Abstractions.Auction;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Mail;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Friends;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.Social.Parties;
using Carbon.Abstractions.Social.Vault;
using Carbon.Abstractions.World.Codex;
using Carbon.Abstractions.World.Commerce.Trading;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.World.Sinks.Combat;
using Carbon.Abstractions.World.Sinks.Economy;
using Carbon.Abstractions.World.Sinks.Environment;
using Carbon.Abstractions.World.Snapshots.Combat;
using Carbon.Abstractions.World.Snapshots.Entities;
using Carbon.Abstractions.World.Snapshots.Environment;
using Carbon.Abstractions.World.Snapshots.Player;
using Carbon.Abstractions.World.Travel;
using Carbon.Contracts.Adventures.Achievements;
using Carbon.Contracts.Adventures.Codex;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Characters;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Pets;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Items.Auctions;
using Carbon.Contracts.Items.Exchange;
using Carbon.Contracts.Items.Forge;
using Carbon.Contracts.Items.Inventory;
using Carbon.Contracts.Items.Mail;
using Carbon.Contracts.Items.Traders;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Travel;
using Carbon.Contracts.Social.Chat;
using Carbon.Contracts.Social.Commands;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Parties;
using Carbon.Economy.Vault;
using Carbon.Runtime.Networking;
using Carbon.Runtime.Networking.Sinks.Commands;
using Carbon.Runtime.Networking.Sinks.Economy;
using Carbon.Runtime.Networking.Sinks.Social;
using Carbon.Host.Tests.Fakes;
using Carbon.Items.Containers;
using Carbon.Maps.Building.Furnaces;
using Carbon.Maps.Building.Storage;
using Carbon.Progression.Quests;
using Carbon.Simulation.Fishing;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The bytes of every server packet as the sinks write it, against the stored text in <c>SinkBytes.txt</c>:
/// one line for each send, named by its packet. A change of a column, a default or a packet shows as a changed line.
/// </summary>
public sealed partial class SinkBytesTests
{
    private const ulong Connection = 7UL;
    private const long Now = 1_800_000_000_000L;

    private static readonly Guid s_viewer = new("11111111-2222-3333-4444-555555555555");
    private static readonly Guid s_other = new("66666666-7777-8888-9999-aaaaaaaaaaaa");

    private static readonly ushort[] s_offered = [1, 2];
    private static readonly int[] s_prices = [10, 20];
    private static readonly ushort[] s_remaining = [5, 6];
    private static readonly ushort[] s_bought = [7];
    private static readonly int[] s_boughtPrices = [30];

    [Fact]
    public void EveryServerPacket_ThroughItsSink_WritesTheStoredBytes()
    {
        string[] actual = [.. SendEverything().Select(send => $"{send.Packet}: {send.Hex}")];

        string[] stored = File.ReadAllLines(Path.Combine(RepositoryLayout(), "tests", "server", "Carbon.Host.Tests", "SinkBytes.txt"));

        actual.Should().Equal(stored, "packets and their bytes stay identical");
    }

    [Fact]
    public void EveryServerPacket_LeasedByASink_HasAStoredLine()
    {
        HashSet<string> leased = [.. Directory
            .GetFiles(Path.Combine(RepositoryLayout(), "server", "Carbon.Runtime", "Networking"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => LeasedType().Matches(File.ReadAllText(file)).Select(match => match.Groups[1].Value))];

        SendEverything().Select(send => send.Packet).Should().Contain(leased, "a packet without a line is not pinned");
    }

    private static List<(string Packet, string Hex)> SendEverything()
    {
        SynchronousConnectionHub hub = new();
        List<byte[]> frames = [];
        SynchronousConnection connection = new(Connection) { Captured = frames };
        hub.RegisterConnection(connection);
        SessionTransportRegistry registry = new();
        registry.AttachHub(hub);
        List<(string Packet, string Hex)> sends = [];

        void Pin(string packet, Action send)
        {
            frames.Clear();
            send();
            frames.Should().NotBeEmpty($"{packet} is sent to the connection");
            sends.Add((packet, string.Join(' ', frames.Select(Convert.ToHexString))));
        }

        SendWorld(new StreamSender(registry, NullLogger<StreamSender>.Instance), Pin);
        hub.Dispose();
        return sends;
    }

    private static void SendWorld(StreamSender sender, Action<string, Action> pin)
    {
        WorldSinks sinks = global::Carbon.Runtime.Composition.Steps.WireStep.CreateSinks(sender, NullLogger.Instance);
        ulong[] to = [Connection];
        SendEntities(sinks.Entities, pin);
        SendCombat(sinks.Combat, sinks.Statuses, pin, to);
        SendMutations(sinks.Mutations, pin, to);
        SendPlayerState(sinks, pin);
        SendItemWindows(
            sinks.Commerce, sinks.Furnaces, sinks.Chests, sinks.Trades,
            new AuctionSink(sender), new MailSink(sender), pin, to);
        SendEncounters(sinks.Duels, sinks.Pets, sinks.GuildWars, sinks.WorldBoss, sinks.Codex, pin);
        SendSocial(new AchievementSink(sender), sinks.Chat, new PartySink(sender), new SocialSink(sender), pin, to);
        SendCommands(sinks.Commands, new CommandAnswerPort(sender), sinks.Environment, pin);
    }

    private static void SendEntities(IEntityReplicationSink sink, Action<string, Action> pin)
    {
        ArmorVfxSnapshot fx = new(1, 2, 3, 4, 5, 6, 7, 8);
        pin("RestChangedEvent", () => sink.SendRestChangedEvent([Connection], 1UL, (RestMode)2, 3, 4));
        pin("EntityEnteredViewEvent", () => sink.SendEntityEnteredViewEvent(Connection, new EntitySpawnSnapshot(
            101UL, (EntityKind)1, 5, "walker", 1.5f, 2.5f, 3.5f, 4.5f, 0.5f, 60f, 100f, 11, 12, 13, 14, 15, 9, 3, 2,
            (LootCurrency)1, 44UL, 500U, default, (MonsterRank)2, 3, fx, 4, 999UL)));
        pin("EntityLeftViewEvent", () => sink.SendEntityLeftViewEvent(Connection, 101UL));
        pin("EntityDeltaBatchEvent", () => sink.SendEntityDeltaBatchEvent(
            Connection, 30UL, 4U, 10f, 20f, [new(1UL, 1f, 2f, 3f, 4f, 50f, 0.5f, 3), new(2UL, 5f, 6f, 7f, 8f, 60f)]));
        pin("EntityEquipmentChangedEvent", () => sink.SendEntityEquipmentChangedEvent([Connection], new EquipmentLook(102UL, 1, 2, 3, 4, 5, 6, 700UL, 120f, 2, fx)));
    }

    private static void SendCombat(ICombatEventSink combat, IStatusEffectSink statuses, Action<string, Action> pin, ulong[] to)
    {
        pin("CombatHitEvent", () => combat.SendCombatHitEvent(to, new CombatHitSnapshot(1UL, 2UL, 12.5f, 40f, true, false, 3, 2)));
        pin("SkillCastEvent", () => combat.SendSkillCastEvent(to, 1UL, 2, 0.5f, -0.5f, 3));
        pin("PlayerActedEvent", () => combat.SendPlayerActedEvent(to, 1UL, (PlayerAct)1, 8, 0.25f, 0.75f));
        pin("ChargeLitEvent", () => combat.SendChargeLitEvent(to, new ChargeLitSnapshot(1f, 2f, 3f, 4f, 2.5f, 90UL)));
        pin("EntityAttackPhaseEvent", () => combat.SendEntityAttackPhaseEvent(to, new AttackPhaseSnapshot(
            9UL, (AttackKind)1, (AttackPhase)1, (AttackAreaShape)1, 1f, 2f, 3f, 4f, 5f, 0.5f, 20, 0.5f, 2)));
        pin("StatusEffectsChangedEvent", () => statuses.SendStatusEffects(Connection, [new(1, 2, 300U, 400U, 1.5f, 1, 7, 3), new(4, 1, 5U, 6U, 2f, 2, 9)]));
    }

    private static void SendMutations(IWorldMutationSink sink, Action<string, Action> pin, ulong[] to)
    {
        pin("MapPropChangedEvent", () => sink.SendPropChanged(to, 3, 4, 12f, true, 2));
        pin("MapStructureChangedEvent", () => sink.SendStructureChanged(to, 3, 4, 5, 1, true, true));
        pin("MutationResult", () => sink.SendBuildRefusal(Connection, (OpStatus)2));
        pin("FarmPlotsChangedEvent", () => sink.SendFarmPlot(to, new FarmPlotWire { TileX = 3, TileY = 4, Crop = (CropKind)2, Marks = FarmPlotMarks.Roofed, GrownSeconds = 100, WateredSeconds = 50 }));
        pin("MapConstructionChangedEvent", () => sink.SendConstructionChanged(to, new ConstructionSnapshot(3, 4, 5, 1, 2, 3, 0.5f, true)));
    }

    private static void SendPlayerState(WorldSinks sinks, Action<string, Action> pin)
    {
        IPlayerStateSink sink = sinks.Players;
        pin("InventorySlotChangedEvent", () => sink.SendInventorySlotChangedEvent(Connection, new ItemSlotWire
        {
            SlotIndex = 3,
            Stack = new ItemStackWire { ItemId = 7, Quantity = 4, Durability = 55f, UpgradeLevel = 2, EnchantLines = 0x0102UL, EnchantCount = 2, Sockets = 5 },
            FreshnessSeconds = 30f,
        }));
        pin("ItemDurabilityAlertEvent", () => sink.SendItemDurabilityAlertEvent(Connection, (DurabilityAlertKind)1, 7U, 2));
        pin("ItemBagOpenedEvent", () => sink.SendItemBagOpenedEvent(Connection, 7, [new() { ItemId = 1, Count = 3 }], [2, 4]));
        pin("PlayerStatsChangedEvent", () => sink.SendPlayerStatsChangedEvent(
            Connection,
            new PlayerStatsSnapshot(
                1UL, 2UL, 3f, 4f, 5f, 6f, 7f, 8f, 9f, default, default, new byte[] { 1, 2, 3 },
                new PlayerNeedsSnapshot(10f, 11f, 1, 12f, 13f, true, 0.5f, 14f, 15f, 2, (RestMode)1),
                new ushort[] { 4, 5 }, 6, 2, Now),
            [new CooldownEntry(1, 2.5f), new CooldownEntry(3, 4.5f)]));
        pin("StaminaChangedEvent", () => sink.SendStaminaStatus(Connection, true, 3U));
        pin("MutationResult", () => sink.SendActionRefused(Connection, 42, (OpStatus)3));
        pin("PlayerDiedEvent", () => sink.SendPlayerDiedEvent(Connection, new PlayerDeathSnapshot((DeathCause)1, 4, 5UL, 60L, 70, 8)));
        pin("PlayerOxygenChangedEvent", () => sink.SendPlayerOxygen(Connection, new PlayerOxygenSnapshot(1, 2, 300U, 400U)));
        pin("FishingChangedEvent", () => sinks.Fishing.SendFishingChangedEvent(Connection, new FishingStatusSnapshot((FishingPhase)1, 3, 4, 9U, true, 1200U, (FishSize)2, true, 550U)));
        pin("FishFightStartedEvent", () => sinks.Fishing.SendFishFightStartedEvent(Connection, new FishFightSetup
        {
            ZoneSize = 1,
            MarkStart = 2,
            GaugeStart = 3,
            Fill = 4,
            Drain = 5,
            GraceSteps = 6,
            MaxSteps = 7,
            Rise = 8,
            Fall = 9,
            TopSpeed = 10,
            Bounce = 11,
            Moves = new FishMove[] { new(12, 13), new(14, 15) },
        }));
        pin("AnglerSeenEvent", () => sinks.Fishing.SendAnglerSeenEvent([Connection], 1UL, (SeenCast)3, 3, 4, 9, (FishSize)3));
        pin("QuestChangedEvent", () => sinks.Quests.SendQuestChangedEvent(Connection, new CharacterQuest(2, true, 5L, false) { Answers = new QuestAnswers(1, 2, 2, 1) }));
        pin("TowerChangedEvent", () => sinks.Towers.SendTowerChangedEvent(Connection, new TowerStatusSnapshot(
            (OpStatus)1, (TowerError)1, true, (TowerPhase)1, (TowerEndReason)1, 3, 4, 50, 6, 7, 8, 9, true,
            [new() { ItemId = 3, Count = 5 }],
            [new() { FromFloor = 1, Gold = 2, ChestGold = 3, Bag = 4, GemBag = 5 }])));
        pin("RiftChangedEvent", () => sinks.Rifts.SendRiftChangedEvent(Connection, new RiftStatusSnapshot
        {
            Status = (OpStatus)1,
            Error = (RiftError)1,
            IsReply = true,
            Phase = (RiftPhase)1,
            EndReason = (RiftEndReason)1,
            Tier = 2,
            Level = 3,
            FirstModifier = (RiftModifier)1,
            SecondModifier = (RiftModifier)2,
            Room = 4,
            MonstersLeft = 5,
            SecondsLeft = 60,
            BestTier = 7,
            MaxTier = 8,
            RewardsToday = 9,
            Gold = 10,
            Shards = 11,
            Scrolls = 12,
            ItemsMailed = true,
            SelfIndex = 1,
            MemberCount = 2,
            AgreedMask = 3,
            DownMask = 1,
            AwayMask = 2,
            RespawnSeconds = 5,
            Member0 = "a",
            Member1 = "b",
            Member2 = "c",
            Member3 = "d",
            Member4 = "e",
        }));
        pin("DefenceChangedEvent", () => sinks.Defences.SendDefenceChangedEvent(Connection, new DefenceSnapshot((DefencePhase)1, 3, 4, 2, 5, 6, 70f, 80)));
        pin("LightningWarningEvent", () => sinks.Lightning.SendLightningWarningEvent(Connection, 3f, 4f, 90UL));
        pin("SeasonChangedEvent", () => sinks.Seasons.SendSeasonChangedEvent(Connection, (SeasonKind)1, 1234L));
        pin("TreasureChangedEvent", () => sinks.Treasure.SendTreasureChangedEvent(Connection, (TreasureEvent)1, 2, 3, 4, 5));
        pin("ShrineChangedEvent", () => sinks.Shrines.SendShrineChangedEvent(Connection, (ShrinePhase)1, [new() { TileX = 3, TileY = 5 }, new() { TileX = 4, TileY = 6 }]));
        pin("JourneyChangedEvent", () => sinks.Players.SendJourneyChangedEvent(Connection, (JourneyPhase)1, (JourneyKind)2, (JourneyStop)3, (JourneyGoal)4, 5UL, 6000U));
        pin("SoakChangedEvent", () => sinks.Players.SendSoakChangedEvent(Connection, 10_000U));
        pin("NightSleepChangedEvent", () => sinks.Players.SendNightSleepChangedEvent(Connection, NightSleepState.Offered));
    }

    private static void SendItemWindows(
        ICommerceSink commerce,
        IFurnaceSink furnaces,
        IChestSink chests,
        IPlayerTradeSink trades,
        IAuctionSink auction,
        IMailSink mail,
        Action<string, Action> pin,
        ulong[] to)
    {
        pin("WalletChangedEvent", () => commerce.SendWalletChangedEvent(Connection, 1L, 2L, 3UL));
        pin("OpenTraderReply", () => commerce.SendOpenTraderReply(Connection, new TraderStockSnapshot(
            5UL, (TraderKind)1, 2L, 60, s_offered, s_prices, s_remaining, s_bought, s_boughtPrices, true, 2)));
        pin("EnhancementAnnouncedEvent", () => commerce.SendEnhancementAnnouncedEvent(to, "tester", 7, (EnhancementOutcome)1, 5));
        pin("FurnaceChangedEvent", () => furnaces.SendFurnaceChangedEvent(Connection, new FurnaceStatusSnapshot(
            (OpStatus)1, 3, 4,
            new FurnaceState
            {
                InputItemId = 1,
                InputCount = 2,
                FuelItemId = 3,
                FuelCount = 4,
                OutputItemId = 5,
                OutputCount = 6,
                FuelCharge = 7,
                FuelChargeMax = 8,
            },
            1.5f, 3f, true)));

        ChestState primary = new();
        primary.SetSlot(1, new StoredItemSlot(7, 3, 99UL, 55f, 2, 30f, 0x0102UL, 2, 5));
        ChestState secondary = new();
        secondary.SetSlot(0, new StoredItemSlot(8, 1));
        pin("ChestChangedEvent", () => chests.SendChestChangedEvent(Connection, new ChestStatusSnapshot((OpStatus)1, 3, 4, 0, primary, secondary)));
        pin("ChestChangedEvent", () => chests.SendChestChangedEvent(Connection, new ChestStatusSnapshot((OpStatus)1, 3, 4, 40, null)));
        pin("QuickStackItemsReply", () => chests.SendQuickStack(Connection, 12));
        pin("NearbyStorageChangedEvent", () => chests.SendNearbyStorageChangedEvent(Connection, [new() { ItemId = 1, Total = 3 }, new() { ItemId = 2, Total = 4 }]));

        ItemSlot item = new(7U, 70000, 99UL, 55f, 2, 30f, new ItemEnchantments(0x0102UL, 2), new ItemSockets(5));
        ItemSlot plain = new(8U, 1);
        pin("PlayerTradeInvitedEvent", () => trades.SendPlayerTradeInvitedEvent(Connection, new PlayerTradeInviteSnapshot(5UL, "asker", 30)));
        pin("PlayerTradeChangedEvent", () => trades.SendPlayerTradeChangedEvent(Connection, new PlayerTradeStatusSnapshot(
            1U, (PlayerTradePhase)1, (PlayerTradeResult)1, 5UL, "partner", 2U, 300, TradeConsent.MyLocked | TradeConsent.TheirLocked, 40L, 50L, 1,
            [new PlayerTradeLine(3, item), new PlayerTradeLine(4, plain)])));

        AuctionListingRecord mine = new(1L, Guid.Empty, s_viewer, "me", item, 1, 2, 500L, Now + 90_000L);
        AuctionListingRecord theirs = new(2L, Guid.Empty, s_other, "them", plain, 1, 2, 600L, Now - 1L);
        pin("ListAuctionsReply", () => auction.SendListAuctionsReply(Connection, 2, new AuctionSearchResult(9, [mine, theirs]), s_viewer, Now));
        pin("OwnAuctionsReply", () => auction.SendOwnAuctionsReply(Connection, new AuctionOwnView(
            2, 5, 1L, 2L, 900L, 10, [mine], [new AuctionClaimRecord(3L, 70L, item)], Now)));
        pin("AuctionOutcomeReply", () => auction.SendAuctionOutcomeReply(Connection, (AuctionRequestKind)1, (AuctionResultCode)1));
        pin("ListMailReply", () => mail.SendListMailReply(
            Connection,
            1,
            new MailInbox(70000, 3,
            [
                new MailRecord(1L, s_other, "them", s_viewer, "me", "hello", 25L, [item, plain], Now + 60_000L, true, true),
                new MailRecord(2L, s_other, "them", s_viewer, "me", "bare", 0L, [], Now),
            ]),
            new MailPostageTerms(1L, 2L, 3, 4L),
            Now));
        pin("MailNoticeEvent", () => mail.SendMailNoticeEvent(Connection, (MailRequestKind)1, (MailResultCode)1, 70000));
    }

    private static void SendEncounters(
        IDuelSink duels,
        IPetSink pets,
        IGuildWarSink wars,
        IWorldBossSink bosses,
        ICodexSink codex,
        Action<string, Action> pin)
    {
        pin("DuelChangedEvent", () => duels.SendDuelChangedEvent(Connection, new DuelStatusSnapshot(
            (DuelPhase)1, (DuelResult)1, true, 5UL, 1f, 2f, 3f, 40U, 50U)));

        PetSlotList slots = default;
        slots[0] = new PetSlotSnapshot(1, (PetTrait)1, 2, 3U, 4U, 5, 6, 7U);
        slots[1] = new PetSlotSnapshot(8, (PetTrait)1, 9, 10U, 11U, 12, 13, 14U);
        pin("PetsChangedEvent", () => pets.SendPetsChangedEvent(Connection, new PetStatusSnapshot(
            (PetResult)1, (PetPresence)1, 1, 5UL, true, 2f, 3f, 2, slots)));
        pin("GuildWarChangedEvent", () => wars.SendGuildWarChangedEvent(Connection, new GuildWarStatusSnapshot(
            (GuildWarPhase)1, (GuildWarResult)1, "rivals", "RVL", true, true, 1, 2, 3, 4, 5, 6,
            (GuildWarFlagOwner)1, (GuildWarFlagOwner)2, (GuildWarFlagOwner)1, 70U, 80U, 9)));
        pin("WorldBossChangedEvent", () => bosses.SendWorldBossChangedEvent(Connection, new WorldBossStatusSnapshot(
            (WorldBossPhase)1, 2, 3f, 4f, 50U, 600, 70, 8, 9, true, 100L, 11, 12)));
        pin("CodexChangedEvent", () => codex.SendCodexStatus(Connection, new WorldCodexOutcome(3U, [new() { ArchetypeId = 1, Kills = 3U }, new() { ArchetypeId = 2, Kills = 4U }], [5], [new() { ArchetypeId = 6, ItemId = 7 }], [new() { ItemId = 8, Grams = 900U }])));
        pin("CodexProgressedEvent", () => codex.SendCodexProgress(Connection, (CodexProgressKind)1, 2, 3U, [4, 5]));
    }

    private static void SendSocial(
        IAchievementSink achievements,
        IChatSink chat,
        IPartySink party,
        ISocialSink social,
        Action<string, Action> pin,
        ulong[] to)
    {
        pin("AchievementsChangedEvent", () => achievements.SendAchievementsChangedEvent(Connection, (AchievementResult)1, "title", [1U, 2U], ["a"]));
        pin("PlayerTitlesChangedEvent", () => achievements.SendPlayerTitles(to, true, [new() { Name = "me", TitleId = "title" }]));
        pin("ChatMessageEvent", () => chat.SendChatMessageEvent(to, (ChatChannel)1, 5UL, "sender", "text", true));
        pin("SystemNoticeEvent", () => chat.SendSystemNoticeEvent(to, (SystemNoticeKind)1, ["x", "y"], 7U));
        pin("ChatSettingsChangedEvent", () => chat.SendChatSettingsChangedEvent(Connection, 25));
        pin("BlockedListChangedEvent", () => chat.SendBlockedListChangedEvent(Connection, ["foe"]));
        pin("PartyPingedEvent", () => party.SendPartyPingedEvent(to, "pinger", 3, 4, (PartyPingKind)1));
        pin("PartyChangedEvent", () => party.SendPartyChangedEvent(Connection, new PartyStatusView([new() { Name = "a", IsOnline = true }, new() { Name = "b" }], 0, 1)));
        pin("PartyVitalsChangedEvent", () => party.SendPartyVitalsChangedEvent(to, 1, new PartyVitalsSnapshot(2, 3, 4, 5, 6UL, 7, 8, "overworld", true)));
        pin("FriendListChangedEvent", () => social.SendFriendListChangedEvent(Connection, new FriendListView([new() { Name = "f", IsOnline = true, Power = 2UL, ClassId = (HeroArchetypeClass)3, LastOnlineAtUnixMs = 4L }])));
        pin("FriendPresenceChangedEvent", () => social.SendFriendPresenceChangedEvent(to, new FriendWire { Name = "f", IsOnline = true, Power = 9UL, ClassId = HeroArchetypeClass.Arcanist, LastOnlineAtUnixMs = 3L }));
        pin("GuildChangedEvent", () => social.SendGuildChangedEvent(Connection, new GuildInfoView(
            "guild", "GLD", (GuildRank)1,
            [new() { Name = "m", Rank = (GuildRank)1, IsOnline = true, Power = 2UL, ClassId = (HeroArchetypeClass)3, LastOnlineAtUnixMs = 4L }],
            100U, 5L, "notice", 6, 7UL)));
        pin("GuildTagsChangedEvent", () => social.SendGuildTags(to, true, [new() { Name = "m", Tag = "GLD" }]));
        pin("ListGuildsReply", () => social.SendGuildDirectory(Connection, new GuildDirectoryView(
            1, 2, 3, (GuildDirectorySort)1,
            [
                new()
                {
                    Rank = 1,
                    Name = "n",
                    Tag = "t",
                    LeaderName = "l",
                    MemberCount = 4,
                    OnlineCount = 5,
                    MaxMembers = 6,
                    TotalPower = 7UL,
                    AveragePower = 8UL,
                    CreatedAtUnixMs = 9L,
                    Notice = "note",
                    Renown = 10U,
                },
            ],
            ["AAA"])));
        pin("GuildApplicationsChangedEvent", () => social.SendGuildApplications(to, new GuildApplicationsView([new() { Name = "ap", Power = 1UL, ClassId = HeroArchetypeClass.Arcanist, IsOnline = true, AppliedAtUnixMs = 3L }])));
        pin("GuildVaultChangedEvent", () => social.SendGuildVaultChangedEvent(Connection, new GuildVaultView(
            (GuildVaultResult)1, (GuildVaultAction)1, 2, 30, 40L, 50L, 60L, 7,
            [new GuildVaultSlotRecord(3, new ItemSlot(7U, 4, 99UL, 55f, 2, 30f, new ItemEnchantments(0x0102UL, 2), new ItemSockets(5)))])));
        pin("GuildVaultLogChangedEvent", () => social.SendGuildVaultLogChangedEvent(Connection, [new GuildVaultLogEntry(s_viewer, "who", (GuildVaultLogKind)1, 7, 8L, Now)]));
    }

    private static void SendCommands(
        ICommandSink commands,
        ICommandAnswerPort answers,
        IWorldEnvironmentSink environment,
        Action<string, Action> pin)
    {
        pin("CommandTreeChangedEvent", () => commands.SendCommandTree(Connection, ["a", "b"]));
        pin("CommandFeedbackEvent", () => commands.SendCommandFeedbackEvent(Connection, (CommandFeedbackCode)1, true, ["x"]));
        pin("CommandFeedbackEvent", () => answers.AnswerAsync(Connection, 9, (CommandFeedbackCode)1, false, ["y"]).AsTask().IsCompletedSuccessfully.Should().BeTrue());
        pin("WorldEnvironmentChangedEvent", () => environment.SendWorldEnvironment(Connection, new WorldEnvironmentSnapshot(
            1L, true, 2f, (WeatherKind)1, 0.5f, 3UL, (NightEventKind)1, (NightEventPhase)1, 2, true)));
        pin("WorldZoneTransferredEvent", () => environment.SendWorldZoneTransferredEvent(Connection, new WorldTransferOutcome(
            (OpStatus)1, "overworld", (WorldKind)1, "procedural", 2UL, 32f, 0.02f, 3f, 4f, 5UL, 6UL)));
    }

    private static string RepositoryLayout()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Carbon.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Carbon.slnx not found above the test output.");
    }

    [GeneratedRegex(@"PacketFactory<(\w+)>\.Acquire\(\)", RegexOptions.CultureInvariant)]
    private static partial Regex LeasedType();
}

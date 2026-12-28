// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Adventures.Bounties.S2C;
using Carbon.Contracts.Adventures.Codex.S2C;
using Carbon.Contracts.Adventures.Defence;
using Carbon.Contracts.Adventures.Defence.S2C;
using Carbon.Contracts.Adventures.Fishing;
using Carbon.Contracts.Adventures.Fishing.S2C;
using Carbon.Contracts.Adventures.Quests.S2C;
using Carbon.Contracts.Adventures.Rifts;
using Carbon.Contracts.Adventures.Towers;
using Carbon.Contracts.Adventures.Towers.S2C;
using Carbon.Contracts.Adventures.Treasure;
using Carbon.Contracts.Adventures.Treasure.S2C;
using Carbon.Contracts.Adventures.WorldBosses;
using Carbon.Contracts.Adventures.WorldBosses.S2C;
using Carbon.Contracts.Common.Items;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Contracts.Entities.Duels;
using Carbon.Contracts.Entities.Duels.S2C;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Items.Exchange.S2C;
using Carbon.Contracts.Items.Inventory.S2C;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Days.S2C;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Contracts.Maps.Shrines;
using Carbon.Contracts.Maps.Shrines.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.Friends.S2C;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Contracts.Social.Notices;
using Carbon.Contracts.Social.Notices.S2C;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Another hero sees nothing of the last one. Every session of the client is named here: with what it holds of a
/// character and which events empty it, or with why it holds nothing of one. A sign-out empties all of them; a lost
/// connection, a zone change and a new config empty exactly the ones marked. A new session is in neither list and fails
/// <see cref="EverySessionOfTheClient_IsNamed"/>.
/// </summary>
public sealed class CharacterChangeTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-hero-change-{Guid.NewGuid():N}");

    internal static readonly Dictionary<string, Holding> s_holdings = new(StringComparer.Ordinal)
    {
        ["AchievementSession"] = new(
            static c => Get(c, "Parts.Services.Achievements._earned.Count"),
            static c =>
            {
                using SystemNoticeEvent notice = new() { Kind = SystemNoticeKind.AchievementEarned, Args = ["first"] };
                Feed(c, "Parts.Services.Achievements", "OnNotice", notice);
            }),
        ["AuctionSession"] = new(static c => Get(c, "Parts.Services.Auction._active"), static c => Fill(c, "Parts.Services.Auction._active")),
        ["BountySession"] = new(
            static c => c.Bounties.Board.DayNumber,
            static c =>
            {
                using BountyBoardReply status = new() { DayNumber = 3, Contracts = [default] };
                Feed(c, "Parts.Services.Bounties", "OnStatus", status);
            }),
        ["ChatSession"] = new(static c => c.Chat.WorldFeeDiamonds, static c => Set(c, "Parts.Services.Chat._worldFee", 5)),
        ["ChestSession"] = new(static c => Get(c, "Parts.Services.Chest._active"), static c => Fill(c, "Parts.Services.Chest._active")),
        ["CodexSession"] = new(
            static c => c.Codex.View.IsItemDiscovered(1),
            static c =>
            {
                using CodexChangedEvent status = new() { DiscoveredItemIds = [1] };
                Feed(c, "Parts.Services.Codex", "OnStatus", status);
            }),
        ["DeathSession"] = new(
            static c => c.Death.View,
            static c =>
            {
                using PlayerDiedEvent death = new();
                Feed(c, "Parts.Services.Death", "OnPlayerDiedEvent", death);
            }),
        ["DefenceSession"] = new(
            static c => Get(c, "Parts.Services.Defence._view"),
            static c =>
            {
                using DefenceChangedEvent status = new() { Phase = DefencePhase.Active, Wave = 1, WaveCount = 3 };
                Feed(c, "Parts.Services.Defence", "OnStatus", status);
            }),
        ["DuelSession"] = new(
            static c => c.Duels.Current,
            static c =>
            {
                using DuelChangedEvent status = new() { Phase = DuelPhase.Fighting, TimeLeftMs = 60_000U };
                Feed(c, "Parts.Services.Duels", "OnStatus", status);
            }),
        ["EnvironmentSession"] = new(
            static c => Get(c, "Parts.Scene.Sky._state"),
            static c =>
            {
                using WorldEnvironmentChangedEvent sync = new();
                c.Feature<EnvironmentSession>().OnWorldEnvironmentChangedEvent(sync);
            }),
        ["FarmingSession"] = new(
            static c => Get(c, "Parts.Services.Farming.Plots._plots.Count"),
            static c =>
            {
                using FarmPlotsChangedEvent plots = new()
                {
                    Plots = [new FarmPlotWire { TileX = 1, TileY = 2, Crop = CropKind.Wheat }],
                };
                Feed(c, "Parts.Services.Farming", "OnPlotSync", plots);
            }),
        ["FishingSession"] = new(
            static c => c.Fishing.View,
            static c =>
            {
                using FishingChangedEvent status = new() { Phase = FishingPhase.Waiting, TileX = 1, TileY = 1 };
                Feed(c, "Parts.Services.Fishing", "OnStatus", status);
            }),
        ["ForgeSession"] = new(static c => c.Forge.FeedbackTimer, static c => Set(c, "Parts.Hero.ForgeResults.FeedbackTimer", 0.6f)),
        ["FurnaceSession"] = new(static c => Get(c, "Parts.Services.Smelting._active"), static c => Fill(c, "Parts.Services.Smelting._active")),
        ["GuildVaultSession"] = new(static c => Get(c, "Parts.Services.Social._vault._active"), static c => Fill(c, "Parts.Services.Social._vault._active")),
        ["GuildWarSession"] = new(
            static c => c.GuildWars.LastNotice,
            static c =>
            {
                using GuildWarChangedEvent status = new() { Phase = GuildWarPhase.Ended, Result = GuildWarResult.Victory, OpponentName = "Wolves" };
                Feed(c, "Parts.Services.GuildWars", "OnStatus", status);
            }),
        ["InventorySession"] = new(
            static c => c.GetInventorySlot(0),
            static c =>
            {
                using InventorySlotChangedEvent slot = new() { Slot = new ItemSlotWire { SlotIndex = 0, Stack = new ItemStackWire { ItemId = 1, Quantity = 1 } } };
                Feed(c, "Parts.Carried.Inventory", "OnSlotChanged", slot);
            }),
        ["LightningSession"] = new(
            static c => ((Array)Get(c, "Parts.Services.Lightning._strikes")!).GetValue(0),
            static c =>
            {
                using LightningWarningEvent warning = new() { X = 3f, Y = 4f };
                Invoke(Get(c, "Parts.Services.Lightning")!, "OnWarning", warning, 0.0, 30);
            }),
        ["LocalActionState"] = new(
            static c => (c.Pose.Action, c.Pose.HitFlashTimer, c.Pose.VignetteTimer, Get(c, "Parts.Carried.Action._running._combo._started")),
            static c =>
            {
                Invoke(Get(c, "Parts.Carried.Action")!, "Begin", ActionAnimationKind.SwordSlash, Vector2.UnitX, 0U, 0f, false, false);
                Set(c, "Parts.Carried.Action.HitFlashTimer", 0.16f);
                Set(c, "Parts.Carried.Action.VignetteTimer", 0.5f);
            }),
        ["LuckyWheelSession"] = new(static c => c.LuckyWheel.IsPending, static c => Set(c, "Parts.Hero.LuckyWheel._pendingFlag", 1)),
        ["MailSession"] = new(static c => (c.Mail.Unread, c.Mail.Active), static c => Set(c, "Parts.Services.Mail._unread", 3)),
        ["PartySession"] = new(
            static c => c.Parties.Current?.Members.Count,
            static c =>
            {
                using PartyChangedEvent status = new() { Members = [new PartyMemberWire { Name = "Lan", IsOnline = true }] };
                Feed(c, "Parts.Services.Party", "OnStatus", status);
            }),
        ["PetSession"] = new(static c => Get(c, "Parts.Services.Pets._current"), static c => Fill(c, "Parts.Services.Pets._current")),
        ["PlayerTradeSession"] = new(
            static c => c.PlayerTrade.Invites.Count,
            static c =>
            {
                using PlayerTradeInvitedEvent invite = new() { RequesterNetworkId = 7UL, RequesterName = "Lan", ExpiresInSeconds = 30 };
                Feed(c, "Parts.Services.PlayerTrade", "OnInvite", invite);
            }),
        ["NightSleepSession"] = new(
            static c => c.Pose.Sleep.Night.State,
            static c =>
            {
                using NightSleepChangedEvent status = new() { State = NightSleepState.Offered };
                Feed(c, "Parts.Carried.NightSleep", "OnNightSleepChangedEvent", status);
            }),
        ["QuestSession"] = new(
            static c => c.Quests.View,
            static c =>
            {
                using QuestChangedEvent status = new() { Completed = 1 };
                Feed(c, "Parts.Services.Quests", "OnStatus", status);
            }),
        ["RiftSession"] = new(
            static c => c.Rift.View.Phase,
            static c => Set(c, "Parts.Services.Rift._view", new RiftView { Phase = RiftPhase.Offer })),
        ["SeasonSession"] = new(
            static c => c.Season.View,
            static c =>
            {
                using SeasonChangedEvent status = new() { Season = SeasonKind.Tet, EndsAtUnixMs = 1000L };
                Feed(c, "Parts.Services.Season", "OnStatus", status);
            }),
        ["SocialSession"] = new(
            static c => c.Social.Snapshot.Friends.Count,
            static c =>
            {
                using FriendListChangedEvent friends = new() { Friends = [new FriendWire { Name = "Lan" }] };
                Feed(c, "Parts.Services.Social", "OnFriendListChangedEvent", friends);
            }),
        ["StatusEffectSession"] = new(
            static c => c.LocalStatusEffects.Count,
            static c =>
            {
                using StatusEffectsChangedEvent sync = new()
                {
                    Effects = new StatusEffectWire[] { new() { EffectId = 1, Stacks = 1, RemainingMs = 30_000U, DurationMs = 30_000U, Magnitude = 1f, Level = 1 } },
                };
                c.Feature<StatusEffectSession>().OnStatusEffectsChangedEvent(sync);
            }),
        ["TowerSession"] = new(
            static c => c.Tower.View.Phase,
            static c =>
            {
                using TowerChangedEvent status = new() { Phase = TowerPhase.Fighting, Floor = 2 };
                Feed(c, "Parts.Services.Tower", "OnStatus", status);
            }),
        ["TraderSession"] = new(static c => c.Trading.ActiveTrader, static c => Fill(c, "Parts.Services.Trading._activeTrader")),
        ["TravelSession"] = new(
            static c => c.Travel.Shrines,
            static c =>
            {
                using ShrineChangedEvent status = new() { Used = [new ShrineTileWire { TileX = 1, TileY = 1 }] };
                Feed(c, "Parts.Services.Travel", "OnShrineChangedEvent", status);
            }),
        ["TreasureSession"] = new(
            static c => c.Treasure.View,
            static c =>
            {
                using TreasureChangedEvent status = new() { Event = TreasureEvent.Circle, RadiusTiles = 8 };
                Feed(c, "Parts.Services.Treasure", "OnStatus", status);
            }),
        ["WaterSession"] = new(
            static c => c.LocalWater.MaxOxygenSeconds,
            static c =>
            {
                using PlayerOxygenChangedEvent oxygen = new() { OxygenMs = 5_000, MaxOxygenMs = 30_000 };
                Invoke(Get(c, "Parts.Hero.Locomotion.Oxygen")!, "OnPlayerOxygenChangedEvent", oxygen);
            }),
        ["WorldBossSession"] = new(
            static c => Get(c, "Parts.Services.WorldBoss._view"),
            static c =>
            {
                using WorldBossChangedEvent status = new() { Phase = WorldBossPhase.Active, TimeLeftMs = 60_000U };
                Feed(c, "Parts.Services.WorldBoss", "OnStatus", status);
            }),
    };

    // Why a session is not in the table above.
    private static readonly Dictionary<string, string> s_holdsNothingOfACharacter = new(StringComparer.Ordinal)
    {
        ["ConstructionSession"] = "markers of the world",
        ["DismissedSession"] = "stops the reconnect",
        ["GameConfigSession"] = "the server's config",
        ["GrowthSession"] = "sends requests",
        ["LocalStatsSession"] = "writes the local player state, which is reset as a whole",
        ["LocomotionSession"] = "predicts from the local player state; its oxygen is the water session",
        ["MovementSession"] = "movement ticks, restarted on every entry",
        ["MultiplayerSession"] = "composes the others",
        ["RemoteEntitySession"] = "the entities of the world",
        ["RemoteFrameSession"] = "how villagers regard and pets rest, for the entities of the world",
        ["OtherActsSession"] = "what the others do",
        ["CombatHitSession"] = "shows blows",
        ["RepairSession"] = "the last answer, read only when its serial moves",
        ["StationSession"] = "reads the world",
        ["ZoneWorldSession"] = "the world itself",
    };

    // What empties each entry above besides a sign-out, which empties all of them. A session that is not listed here keeps
    // what it holds over a lost connection, a zone change and a new config.
    // Who forgets when, in the order the lines run: the features first, without the world's lock, then what is forgotten
    // in one hold of it. A change of the list is made here too, knowingly.
    private static readonly (string Who, Partings At)[] s_lines =
    [
        ("GameConfigSession", Partings.SignOut),
        ("StatusEffectSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Entry),
        ("LocomotionSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("LocalActionState", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Entry),
        ("ForgeSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Entry),
        ("LuckyWheelSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Entry),
        ("EnvironmentSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("ChatSession", Partings.SignOut | Partings.HeroLeft),
        ("AchievementSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Entry | Partings.Return),
        ("BountySession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("SocialSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("openMail", Partings.LinkLost),
        ("MailSession", Partings.SignOut | Partings.HeroLeft),
        ("AuctionSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("TraderSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("FurnaceSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("ChestSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("ChestSession", Partings.Arrival),
        ("ChestSession", Partings.Arrival),
        ("CodexSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("PlayerTradeSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("DuelSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("GuildWarSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("PartySession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("partyPings", Partings.Journey),
        ("PetSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("DeathSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("FishingSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("FarmingSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("QuestSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("TreasureSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("WorldBossSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("SeasonSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("TowerSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("TowerSession", Partings.Journey),
        ("RiftSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("TravelSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft),
        ("NightSleepSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("DefenceSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("LightningSession", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("queuedEvents", Partings.SignOut | Partings.HeroLeft),
        ("generation", Partings.SignOut | Partings.HeroLeft),
        ("figures", Partings.LinkLost | Partings.SignOut | Partings.HeroLeft | Partings.Entry | Partings.Return | Partings.Journey),
        ("purse", Partings.Entry),
        ("walletNumber", Partings.Return),
        ("needs", Partings.Entry | Partings.Return),
        ("zone", Partings.SignOut | Partings.HeroLeft),
        ("drawn", Partings.SignOut | Partings.HeroLeft | Partings.Entry | Partings.Journey),
        ("notices", Partings.SignOut | Partings.HeroLeft | Partings.Entry),
        ("changedChunks", Partings.SignOut | Partings.HeroLeft | Partings.Arrival | Partings.Answer),
        ("chunkRequests", Partings.Arrival | Partings.Answer),
        ("bag", Partings.SignOut | Partings.HeroLeft | Partings.Entry),
        ("prediction", Partings.SignOut | Partings.HeroLeft),
        ("world", Partings.SignOut | Partings.HeroLeft),
        ("construction", Partings.SignOut | Partings.HeroLeft),
        ("comfort", Partings.SignOut | Partings.HeroLeft),
        ("ownFigure", Partings.SignOut | Partings.HeroLeft),
        ("correction", Partings.SignOut | Partings.HeroLeft | Partings.Arrival | Partings.Entry | Partings.Return),
        ("harvest", Partings.SignOut | Partings.HeroLeft | Partings.Journey),
        ("facing", Partings.Entry),
        ("townFacing", Partings.Arrival),
        ("waits", Partings.Entry | Partings.Return),
        ("stamina", Partings.SignOut | Partings.HeroLeft),
        ("hero", Partings.SignOut | Partings.HeroLeft),
        ("earlierSky", Partings.Arrival),
    ];

    public static TheoryData<string, ClearedBy> Events
    {
        get
        {
            TheoryData<string, ClearedBy> data = [];
            foreach (string session in s_holdings.Keys)
            {
                data.Add(session, ClearedBy.WorldLeft);
                data.Add(session, ClearedBy.ConnectionLost);
                data.Add(session, ClearedBy.ZoneLeft);
                data.Add(session, ClearedBy.ConfigApplied);
            }

            return data;
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }

        return ValueTask.CompletedTask;
    }

    [Fact]
    public void EverySessionOfTheClient_IsNamed()
    {
        IEnumerable<string> sessions = typeof(MultiplayerSession).Assembly.GetTypes()
            .Where(static t => t.IsClass && !t.IsNested && t.Name.EndsWith("Session", StringComparison.Ordinal))
            .Select(static t => t.Name);

        // The pose is kept by no session: it is named above all the same.
        sessions.Append(nameof(LocalActionState)).Should().BeEquivalentTo(s_holdings.Keys.Concat(s_holdsNothingOfACharacter.Keys));
    }

    [Fact]
    public async Task PartingList_EveryLine_ForgetsAtExactlyItsPartings()
    {
        MultiplayerSession client = new(new ServerOptions(), new PathOptions { ConfigCacheDirectory = _cache });
        await using (client.ConfigureAwait(true))
        {
            client.PartingList.Lines.Should().Equal(s_lines);
        }
    }

    [Theory]
    [MemberData(nameof(Events))]
    public async Task Event_EmptiesExactlyWhatTheTableSays(string session, ClearedBy happened)
    {
        Holding holding = s_holdings[session];
        bool cleared = happened == ClearedBy.WorldLeft || IsCleared(session, happened);
        MultiplayerSession client = new(new ServerOptions(), new PathOptions { ConfigCacheDirectory = _cache });
        await using (client.ConfigureAwait(true))
        {
            client.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
            object? fresh = holding.Read(client);
            holding.Fill(client);
            holding.Read(client).Should().NotBeEquivalentTo(fresh, "the test has to fill it first");
            object? filled = holding.Read(client);

            await RaiseAsync(client, happened).ConfigureAwait(true);

            holding.Read(client).Should().BeEquivalentTo(cleared ? fresh : filled);
        }
    }

    // Signing out empties every view. A view a feature keeps inside another is forgotten on that feature's lines.
    private static bool IsCleared(string session, ClearedBy happened)
    {
        string who = session switch
        {
            "GuildVaultSession" => "SocialSession",
            "WaterSession" => "LocomotionSession",
            _ => session,
        };
        Partings raised = happened switch
        {
            ClearedBy.ConnectionLost => Partings.LinkLost,
            ClearedBy.ZoneLeft => Partings.Journey | Partings.Arrival,
            ClearedBy.WorldLeft or ClearedBy.None or ClearedBy.ConfigApplied => Partings.None,
            _ => Partings.None,
        };

        return s_lines.Any(line => string.Equals(line.Who, who, StringComparison.Ordinal) && (line.At & raised) != 0);
    }

    private static async Task RaiseAsync(MultiplayerSession client, ClearedBy happened)
    {
        switch (happened)
        {
            case ClearedBy.WorldLeft:
                await client.LogoutAsync().ConfigureAwait(true);
                break;
            case ClearedBy.ConnectionLost:
                Invoke(client, "OnConnectionLost");
                break;
            case ClearedBy.ZoneLeft:
                using (WorldZoneTransferredEvent transfer = new()
                {
                    PlayerNetworkId = 10UL,
                    WorldId = "cave_1",
                    WorldKind = WorldKind.Dungeon,
                    GeneratorKind = "cavern",
                    WorldSeed = 1337UL,
                    Frequency = 0.02f,
                })
                {
                    client.Feature<WorldJourney>().OnWorldZoneTransferredEvent(transfer);
                }

                // The frame applies the move: the world of the next zone is built then.
                client.ReplicatedWorld.Drain(client.Parts.Scene.Inbox);
                break;
            case ClearedBy.ConfigApplied:
                client.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(2, SyncedStructureCatalogTests.ShippedJson()));
                break;
            case ClearedBy.None:
            default:
                throw new ArgumentOutOfRangeException(nameof(happened), happened, "not an event");
        }
    }

    private static object? Get(object root, string path)
    {
        object? at = root;
        foreach (string name in path.Split('.'))
        {
            Type type = at!.GetType();
            const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            at = type.GetField(name, Any) is { } field ? field.GetValue(at) : type.GetProperty(name, Any)!.GetValue(at);
        }

        return at;
    }

    private static void Set(object root, string path, object? value)
    {
        int last = path.LastIndexOf('.');
        object target = Get(root, path[..last])!;
        string name = path[(last + 1)..];
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        if (target.GetType().GetField(name, Any) is { } field)
        {
            field.SetValue(target, value);
        }
        else
        {
            target.GetType().GetProperty(name, Any)!.SetValue(target, value);
        }
    }

    // A view that is a class: any instance will do to see whether it is let go.
    private static void Fill(object root, string path)
    {
        int last = path.LastIndexOf('.');
        Type type = Get(root, path[..last])!.GetType().GetField(path[(last + 1)..], BindingFlags.Instance | BindingFlags.NonPublic)!.FieldType;
        Set(root, path, RuntimeHelpers.GetUninitializedObject(type));
    }

    private static void Feed(MultiplayerSession client, string field, string method, object packet) =>
        Invoke(Get(client, field)!, method, packet);

    private static void Invoke(object target, string method, params object[] arguments) =>
        _ = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.Invoke(target, arguments);

    /// <summary>What a session's view can be emptied by.</summary>
    [Flags]
    public enum ClearedBy
    {
        None = 0,
        WorldLeft = 1,
        ConnectionLost = 2,
        ZoneLeft = 4,
        ConfigApplied = 8,
    }

    internal sealed record Holding(Func<MultiplayerSession, object?> Read, Action<MultiplayerSession> Fill);
}

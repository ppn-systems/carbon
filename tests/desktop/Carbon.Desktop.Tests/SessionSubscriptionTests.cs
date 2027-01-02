// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Networking.Session;
using FluentAssertions;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// Which class takes each packet the server pushes, in the order the classes are called. A packet nobody subscribes is
/// dropped without a word, and where two take one kind the first may change what the second reads, so both are pinned:
/// a subscription added, removed or moved fails here.
/// </summary>
public sealed class SessionSubscriptionTests : IAsyncDisposable
{
    private readonly string _cache = Path.Combine(Path.GetTempPath(), $"carbon-subscriptions-{Guid.NewGuid():N}");
    private readonly MultiplayerSession _client;

    public SessionSubscriptionTests() => _client = new MultiplayerSession(new ServerOptions(), new PathOptions(TestMachine.NewPlayerFolder(), TestMachine.FindModsFolder) { ConfigCacheDirectory = _cache });

    public async ValueTask DisposeAsync()
    {
        await _client.DisposeAsync().ConfigureAwait(false);
        if (Directory.Exists(_cache))
        {
            Directory.Delete(_cache, recursive: true);
        }
    }

    [Fact]
    public void Tcp_EachPacketKind_GoesToItsClassesInOrder()
    {
        using TcpSession tcp = new(new TransportOptions(), new SessionState());
        using CompositeSubscription subscriptions = new();
        _ = this.Subscriber("Tcp").DynamicInvoke(tcp, subscriptions);

        Takers(tcp).Should().BeEquivalentTo(s_tcp, static o => o.WithStrictOrdering());
    }

    [Fact]
    public void Udp_EachPacketKind_GoesToItsClassesInOrder()
    {
        using TcpSession tcp = new(new TransportOptions(), new SessionState());
        using DatagramSession udp = new(tcp);
        using CompositeSubscription subscriptions = new();
        _ = this.Subscriber("Udp").DynamicInvoke(udp, subscriptions);

        Takers(udp).Should().BeEquivalentTo(s_udp, static o => o.WithStrictOrdering());
    }

    // What the connection runs on a fresh session of the TCP or the UDP link.
    private Delegate Subscriber(string link)
    {
        object connection = typeof(MultiplayerSession).GetField("_connection", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_client)!;
        object links = Field(connection, "_links");
        object transport = links.GetType().GetProperty(link)!.GetValue(links)!;
        return (Delegate)Field(transport, "_subscribe");

        static object Field(object owner, string name) =>
            owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
    }

    // Nalix keeps one wrapper per subscription on the message event, in the order they were added; each holds the handler.
    private static SortedDictionary<string, string> Takers(object transport)
    {
        Delegate? raised = null;
        for (Type? type = transport.GetType(); type is not null && raised is null; type = type.BaseType)
        {
            raised = type.GetField("OnMessageReceived", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                ?.GetValue(transport) as Delegate;
        }

        SortedDictionary<string, string> takers = new(StringComparer.Ordinal);
        foreach (Delegate wrapper in raised!.GetInvocationList())
        {
            object closure = wrapper.Target!;
            Delegate handler = (Delegate)closure.GetType().GetField("handler")!.GetValue(closure)!;
            string kind = handler.GetType().GetGenericArguments()[0].Name;
            Type owner = handler.Method.DeclaringType!;
            while (owner.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            {
                owner = owner.DeclaringType!;
            }

            takers[kind] = takers.TryGetValue(kind, out string? before) ? $"{before}, {owner.Name}" : owner.Name;
        }

        return takers;
    }

    private static readonly SortedDictionary<string, string> s_tcp = new(StringComparer.Ordinal)
    {
        ["AchievementsChangedEvent"] = "AchievementSession",
        ["OwnAuctionsReply"] = "AuctionSession",
        ["ListAuctionsReply"] = "AuctionSession",
        ["AuctionOutcomeReply"] = "AuctionSession",
        ["BlockedListChangedEvent"] = "SocialSession",
        ["BountyBoardReply"] = "BountySession",
        ["ChatMessageEvent"] = "ChatSession",
        ["ChatSettingsChangedEvent"] = "ChatSession",
        ["ChestChangedEvent"] = "ChestSession",
        ["CodexProgressedEvent"] = "CodexSession",
        ["CodexChangedEvent"] = "CodexSession",
        ["CombatHitEvent"] = "CombatHitSession",
        ["CommandFeedbackEvent"] = "ChatSession",
        ["CommandTreeChangedEvent"] = "ChatSession",
        ["ConfigManifestChangedEvent"] = "SessionConfigSync",
        ["DefenceChangedEvent"] = "DefenceSession",
        ["Directive"] = "RefusalNotices",
        ["DuelChangedEvent"] = "DuelSession",
        ["EnhancementAnnouncedEvent"] = "LocalStatsSession",
        ["EntityAttackPhaseEvent"] = "OtherActsSession",
        ["EntityDeltaBatchEvent"] = "RemoteEntitySession",
        ["EntityLeftViewEvent"] = "RemoteEntitySession",
        ["EntityEquipmentChangedEvent"] = "RemoteEntitySession",
        ["EntityEnteredViewEvent"] = "RemoteEntitySession",
        ["FarmPlotsChangedEvent"] = "FarmingSession",
        ["FishingChangedEvent"] = "FishingSession",
        ["FishFightStartedEvent"] = "FishingSession",
        ["AnglerSeenEvent"] = "RemoteEntitySession",
        ["FriendListChangedEvent"] = "SocialSession",
        ["FriendPresenceChangedEvent"] = "SocialSession",
        ["FurnaceChangedEvent"] = "FurnaceSession",
        ["GuildApplicationsChangedEvent"] = "SocialSession",
        ["ListGuildsReply"] = "SocialSession",
        ["GuildChangedEvent"] = "SocialSession",
        ["GuildTagsChangedEvent"] = "SocialSession",
        ["GuildVaultLogChangedEvent"] = "GuildVaultSession",
        ["GuildVaultChangedEvent"] = "GuildVaultSession",
        ["GuildWarChangedEvent"] = "GuildWarSession",
        ["InventorySlotChangedEvent"] = "InventorySession",
        ["ItemBagOpenedEvent"] = "InventorySession",
        ["ItemDurabilityAlertEvent"] = "InventorySession",
        ["LightningWarningEvent"] = "LightningSession",
        ["ChargeLitEvent"] = "ChargeSession",
        ["MailNoticeEvent"] = "MailSession",
        ["ListMailReply"] = "MailSession",
        ["MapConstructionChangedEvent"] = "ConstructionSession",
        ["MapPropChangedEvent"] = "MapNews",
        ["MapStructureChangedEvent"] = "MapNews",
        ["ModAssetManifestChangedEvent"] = "SessionModAssetSync",
        ["MutationResult"] = "RefusalNotices",
        ["NearbyStorageChangedEvent"] = "ChestSession",
        ["PartyPingedEvent"] = "PartySession",
        ["PartyChangedEvent"] = "PartySession",
        ["PartyVitalsChangedEvent"] = "PartySession",
        ["PetsChangedEvent"] = "PetSession",
        ["PlayerActedEvent"] = "OtherActsSession",
        ["PlayerDiedEvent"] = "DeathSession",
        ["PlayerOxygenChangedEvent"] = "WaterSession",
        ["PlayerStatsChangedEvent"] = "LocalStatsSession",
        ["PlayerTitlesChangedEvent"] = "AchievementSession",
        ["PlayerTradeInvitedEvent"] = "PlayerTradeSession",
        ["PlayerTradeChangedEvent"] = "PlayerTradeSession",
        ["QuestChangedEvent"] = "QuestSession",
        ["QuickStackItemsReply"] = "ChestSession",
        ["RestChangedEvent"] = "RemoteEntitySession",
        ["RiftChangedEvent"] = "RiftSession",
        ["SeasonChangedEvent"] = "SeasonSession",
        ["ShrineChangedEvent"] = "TravelSession",
        ["SoakChangedEvent"] = "LocalStatsSession",
        ["JourneyChangedEvent"] = "TravelSession",
        ["SkillCastEvent"] = "OtherActsSession",
        ["StaminaChangedEvent"] = "StaminaSession",
        ["StatusEffectsChangedEvent"] = "StatusEffectSession",
        ["SystemNoticeEvent"] = "ChatSession, AchievementSession, BountySession, DismissedSession",
        ["TowerChangedEvent"] = "TowerSession",
        ["NightSleepChangedEvent"] = "NightSleepSession",
        ["OpenTraderReply"] = "TraderSession",
        ["TreasureChangedEvent"] = "TreasureSession",
        ["WalletChangedEvent"] = "LocalStatsSession",
        ["ListWaystonesReply"] = "TravelSession",
        ["WorldBossChangedEvent"] = "WorldBossSession",
        ["WorldEnvironmentChangedEvent"] = "EnvironmentSession",
        ["WorldZoneTransferredEvent"] = "WorldJourney",
    };

    private static readonly SortedDictionary<string, string> s_udp = new(StringComparer.Ordinal)
    {
        ["CombatHitEvent"] = "CombatHitSession",
        ["EntityDeltaBatchEvent"] = "RemoteEntitySession",
    };
}

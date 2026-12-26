// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Networking.Session;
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

    public SessionSubscriptionTests() => _client = new MultiplayerSession(new DesktopOptions { ConfigCacheDirectory = _cache });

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
        ["AchievementStatus"] = "AchievementSession",
        ["AuctionOwnStatus"] = "AuctionSession",
        ["AuctionPage"] = "AuctionSession",
        ["AuctionResult"] = "AuctionSession",
        ["BlockedList"] = "SocialSession",
        ["BountyStatusSync"] = "BountySession",
        ["ChatMessage"] = "ChatSession",
        ["ChatSettings"] = "ChatSession",
        ["ChestStatus"] = "ChestSession",
        ["CodexProgressSync"] = "CodexSession",
        ["CodexStatusSync"] = "CodexSession",
        ["CombatHit"] = "RemoteEntitySession",
        ["CommandFeedback"] = "ChatSession",
        ["CommandTreeSync"] = "ChatSession",
        ["ConfigManifest"] = "SessionConfigSync",
        ["DefenceStatus"] = "DefenceSession",
        ["Directive"] = "RefusalNotices",
        ["DuelStatus"] = "DuelSession",
        ["EnhancementAnnouncement"] = "LocalStatsSession",
        ["EntityAttackPhase"] = "RemoteEntitySession",
        ["EntityDeltaBatch"] = "RemoteEntitySession",
        ["EntityDespawn"] = "RemoteEntitySession",
        ["EntityEquipmentChanged"] = "RemoteEntitySession",
        ["EntitySpawn"] = "RemoteEntitySession",
        ["FarmPlotSync"] = "FarmingSession",
        ["FishingStatus"] = "FishingSession",
        ["FriendList"] = "SocialSession",
        ["FriendPresence"] = "SocialSession",
        ["FurnaceStatus"] = "FurnaceSession",
        ["GuildApplicationsSync"] = "SocialSession",
        ["GuildDirectorySync"] = "SocialSession",
        ["GuildInfo"] = "SocialSession",
        ["GuildTagSync"] = "SocialSession",
        ["GuildVaultLog"] = "GuildVaultSession",
        ["GuildVaultStatus"] = "GuildVaultSession",
        ["GuildWarStatus"] = "GuildWarSession",
        ["InventorySlotChanged"] = "InventorySession",
        ["ItemDurabilityAlert"] = "InventorySession",
        ["LightningWarning"] = "LightningSession",
        ["MailNotice"] = "MailSession",
        ["MailPage"] = "MailSession",
        ["MapConstructionChanged"] = "BuildingSession",
        ["MapPropChanged"] = "ZoneWorldSession",
        ["MapStructureChanged"] = "ZoneWorldSession",
        ["ModAssetManifest"] = "SessionModAssetSync",
        ["MutationResult"] = "RefusalNotices",
        ["NearbyStorage"] = "ChestSession",
        ["PartyPingShown"] = "PartySession",
        ["PartyStatus"] = "PartySession",
        ["PartyVitals"] = "PartySession",
        ["PetStatus"] = "PetSession",
        ["PlayerActed"] = "RemoteEntitySession",
        ["PlayerDeath"] = "DeathSession",
        ["PlayerOxygenSync"] = "WaterSession",
        ["PlayerStatsSync"] = "LocalStatsSession",
        ["PlayerTitleSync"] = "AchievementSession",
        ["PlayerTradeInvite"] = "PlayerTradeSession",
        ["PlayerTradeStatus"] = "PlayerTradeSession",
        ["QuestStatus"] = "QuestSession",
        ["QuickStackResult"] = "ChestSession",
        ["RiftStatus"] = "RiftSession",
        ["SeasonStatus"] = "SeasonSession",
        ["ShrineStatus"] = "TravelSession",
        ["SkillCastBroadcast"] = "RemoteEntitySession",
        ["StaminaStatusSync"] = "LocomotionSession",
        ["StatusEffectSync"] = "StatusEffectSession",
        ["SystemNotice"] = "ChatSession, AchievementSession, BountySession, EnteredElsewhereSession",
        ["TowerStatus"] = "TowerSession",
        ["TraderStock"] = "TraderSession",
        ["TreasureStatus"] = "TreasureSession",
        ["WalletSync"] = "LocalStatsSession",
        ["WaystoneList"] = "TravelSession",
        ["WorldBossStatus"] = "WorldBossSession",
        ["WorldEnvironmentSync"] = "EnvironmentSession",
        ["WorldZoneTransfer"] = "WorldEntrySession",
    };

    private static readonly SortedDictionary<string, string> s_udp = new(StringComparer.Ordinal)
    {
        ["CombatHit"] = "RemoteEntitySession",
        ["EntityAttackPhase"] = "RemoteEntitySession",
        ["EntityDeltaBatch"] = "RemoteEntitySession",
        ["EntityDespawn"] = "RemoteEntitySession",
        ["EntityEquipmentChanged"] = "RemoteEntitySession",
        ["EntitySpawn"] = "RemoteEntitySession",
        ["SkillCastBroadcast"] = "RemoteEntitySession",
    };
}

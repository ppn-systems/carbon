// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Vitals.S2C;
using Carbon.Contracts.Maps.Building.S2C;
using Carbon.Contracts.Maps.Harvesting.S2C;
using Carbon.Contracts.Maps.Travel.S2C;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Networking.World.Lifecycle;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Tests.RecordedRun;

/// <summary>Who takes each packet of the recorded join, and how the session is put on the scripted link: one place that knows its classes.</summary>
internal sealed class JoinRunFeatures(MultiplayerSession session) : IDisposable
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private readonly CompositeSubscription _subscriptions = new();

    /// <summary>Puts the session on a link that is signed in, its features listening, with the config taken as synced.</summary>
    public void SignIn(TcpSession tcp, ConfigCatalog config)
    {
        object link = Field(Field(session.Connection, "_links"), "Tcp");
        link.GetType().GetField("_session", Any)!.SetValue(link, tcp);
        _ = session.Connection.State.Connecting();
        _ = session.Connection.State.Linked();
        _ = session.Connection.State.SignedIn();
        session.Parts.Features.Subscribe(tcp, _subscriptions);

        GameConfigSession data = session.Feature<GameConfigSession>();
        data.Apply(config);
        object sync = data.Config;
        ((TaskCompletionSource<ConfigCatalog>)Field(sync, "_configReady")).SetResult(config);
    }

    /// <summary>Signs the same link in again, after a sign-out.</summary>
    public void SignInAgain() => _ = session.Connection.State.SignedIn();

    public void Take(WalletChangedEvent packet) => session.Feature<LocalStatsSession>().OnWalletChangedEvent(packet);

    public void Take(PlayerStatsChangedEvent packet) => session.Feature<LocalStatsSession>().OnPlayerStatsChangedEvent(packet);

    public void Take(EntityEnteredViewEvent packet) => session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(packet);

    public void Take(CombatHitEvent packet) => session.Feature<CombatHitSession>().OnCombatHitEvent(packet);

    public void Take(WorldZoneTransferredEvent packet) => session.Feature<WorldJourney>().OnWorldZoneTransferredEvent(packet);

    public void Take(MapPropChangedEvent packet) => session.Feature<MapNews>().OnMapPropChangedEvent(packet);

    public void Take(MapStructureChangedEvent packet) => session.Feature<MapNews>().OnMapStructureChangedEvent(packet);

    /// <summary>Gets whether no chunk request is being made or waits to be.</summary>
    public bool ChunkRequestsAreDone =>
        ((SemaphoreSlim)Field(session.ChunkFetch, "_gate")).CurrentCount == 4;

    public Task<bool> RejoinAsync(TcpSession tcp) => session.Entry.RejoinAsync(
        tcp, RequestOptions.Default.WithTimeout(10_000).WithEncrypt(false), CancellationToken.None);

    public void Dispose() => _subscriptions.Dispose();

    public void LoseTheConnection() => _ = typeof(MultiplayerSession).GetMethod("OnConnectionLost", Any)!.Invoke(session, null);

    internal static object Field(object of, string name)
    {
        Type type = of.GetType();
        return type.GetField(name, Any) is { } field ? field.GetValue(of)! : type.GetProperty(name, Any)!.GetValue(of)!;
    }
}

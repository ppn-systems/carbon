// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Testing;
using Carbon.Abstractions.World.Snapshots;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Entities.Movement.C2S;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Identity.SignIn;
using Carbon.Contracts.Identity.SignIn.C2S;
using Carbon.Contracts.Identity.SignIn.S2C;
using Carbon.Host.Networking;
using Carbon.Infrastructure.Security;
using Carbon.Infrastructure.Configuration;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Datagrams;
using Nalix.Codec.DataFrames;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Objects;
using Nalix.Hosting;
using Nalix.Network.Connections;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// One tick's entity delta reaches a client over the real authenticated UDP transport, however many rows it holds.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class EntityDeltaDatagramTests
{
    private const ulong Tick = 4242UL;
    private const uint Ack = 77U;
    private const float SelfX = 12.5f;
    private const float SelfY = -8f;


    [Theory]
    [InlineData(1)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(60)]
    [InlineData(200)]
    public async Task SendEntityDeltaBatch_OverDatagram_DeliversEveryRowInOrder(int rows)
    {
        string database = Path.Combine(Path.GetTempPath(), $"carbon-delta-udp-{Guid.NewGuid():N}.db");
        using ObjectPoolManager pool = new();
        PacketRegistry.Configure(pool);
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={database}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            using TestAccounts auth = new(new SqlAccountStore(new SqliteDatabase(factory)), new SqlCharacterStore(new SqliteDatabase(factory)), new Pbkdf2PasswordHasher());

            SessionTransportRegistry registry = new();
            ListenerSettings listeners = new() { TcpPort = FreeTcpPort(), UdpPort = FreeUdpPort(), WebSocketPort = 0 };
            NetworkApplication app = new TestHostNetwork(listeners, auth.Services, TestWorld.CreateDirectory(new TestSinks(), static dependencies => dependencies), registry).Build();
            await using (app.ConfigureAwait(true))
            {
                await app.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
                TcpSession tcp = new(
                    new TransportOptions { Address = "127.0.0.1", Port = listeners.TcpPort!.Value, AllowTofu = true, PersistTofuKey = false, EncryptRequestsByDefault = true },
                    null);
                await using (tcp.ConfigureAwait(true))
                {
                    await SignInAsync(tcp, listeners.TcpPort!.Value).ConfigureAwait(true);
                    DatagramSession udp = new(tcp);
                    await using (udp.ConfigureAwait(true))
                    {
                        await this.PushAndVerifyAsync(udp, registry, rows).ConfigureAwait(true);
                    }
                }
            }
        }
        finally
        {
            PacketRegistry.Configure(null);
            SqliteConnection.ClearAllPools();
            File.Delete(database);
        }
    }

    private async Task PushAndVerifyAsync(DatagramSession udp, SessionTransportRegistry registry, int rows)
    {
        object gate = new();
        List<ulong> received = [];
        List<(ulong Tick, uint Ack, float X, float Y)> heads = [];
        TaskCompletionSource complete = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using IDisposable subscription = udp.On<EntityDeltaBatchEvent>(batch =>
        {
            lock (gate)
            {
                heads.Add((batch.ServerTick, batch.LastProcessedClientTick, batch.SelfPositionX, batch.SelfPositionY));
                for (int i = 0; i < batch.NetworkIds.Length; i++)
                {
                    ulong id = batch.NetworkIds.Span[i];

                    // Every column must stay aligned with its id in every slice.
                    if (batch.PositionsX.Span[i] == id && batch.VisualEffects.Span[i] == (ushort)id)
                    {
                        received.Add(id);
                    }
                }

                if (received.Count >= rows)
                {
                    _ = complete.TrySetResult();
                }
            }
        });
        await udp.ConnectAsync("127.0.0.1", null).ConfigureAwait(true);
        ulong sessionId = await BindDatagramAsync(udp, registry).ConfigureAwait(true);

        EntityDeltaEntry[] entries = new EntityDeltaEntry[rows];
        for (int i = 0; i < rows; i++)
        {
            ulong id = (ulong)i + 1;
            entries[i] = new EntityDeltaEntry(id, id, 2f, 3f, 4f, 5f, 6f, (ushort)id);
        }

        WorldSinks sink = global::Carbon.Host.Composition.WireStep.CreateSinks(new StreamSender(registry, NullLogger<StreamSender>.Instance), NullLogger.Instance);
        sink.Entities.SendEntityDeltaBatchEvent(sessionId, Tick, Ack, SelfX, SelfY, entries);

        _ = await Task.WhenAny(complete.Task, Task.Delay(Eventually.Limit)).ConfigureAwait(true);
        lock (gate)
        {
            received.Should().Equal(entries.Select(e => e.NetworkId), "every changed row of the tick reaches the client, in order");
            heads.Should().OnlyContain(h => h.Equals(ValueTuple.Create(Tick, Ack, SelfX, SelfY)), "every slice carries the tick, ack and own position");
        }
    }

    /// <summary>The server learns a datagram session from its first packet, which is a move input here as in the client.</summary>
    private static async Task<ulong> BindDatagramAsync(DatagramSession udp, SessionTransportRegistry registry)
    {
        using CancellationTokenSource deadline = new(Eventually.Limit);
        IConnectionHub hub = InstanceManager.Instance.GetExistingInstance<IConnectionHub>()!;
        for (uint clientTick = 1; ; clientTick++)
        {
            using MoveCharacter input = new() { ClientTick = clientTick };
            await udp.SendAsync(input, DeliveryMethod.UnreliableSequenced, 1, deadline.Token).ConfigureAwait(true);
            foreach (IConnection connection in hub.ListConnections())
            {
                if (connection is DatagramConnection datagram && registry.TryGetDatagramConnection(datagram.StreamConnectionId, out _))
                {
                    return datagram.StreamConnectionId;
                }
            }

            await Task.Delay(50, deadline.Token).ConfigureAwait(true);
        }
    }

    private static async Task SignInAsync(TcpSession tcp, ushort port)
    {
        using CancellationTokenSource deadline = new(Eventually.Limit);
        _ = await tcp.ConnectWithResumeAsync("127.0.0.1", port, deadline.Token).ConfigureAwait(true);
        RequestOptions request = RequestOptions.Default.WithTimeout(15_000).WithEncrypt(true).WithFailOnDirective(true);
        using RegisterAccount register = new() { Username = "crowdwatcher", Password = "crowd-test-password", ClientProtocolVersion = WireProtocol.Version };
        using SignInResultEvent account = await tcp.RequestAsync<SignInResultEvent>(register, request).ConfigureAwait(true);
        account.Status.Should().Be(AuthStatus.Ok);
    }

    private static ushort FreeTcpPort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return (ushort)((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static ushort FreeUdpPort()
    {
        using UdpClient udp = new(new IPEndPoint(IPAddress.Loopback, 0));
        return (ushort)((IPEndPoint)udp.Client.LocalEndPoint!).Port;
    }
}

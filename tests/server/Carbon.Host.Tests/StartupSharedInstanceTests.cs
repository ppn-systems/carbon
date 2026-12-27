// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.World.Sinks;
using Carbon.Abstractions.Identity;
using Carbon.Host.Composition;
using Carbon.Testing;
using Carbon.Infrastructure.Configuration;
using Carbon.Host.Networking;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Nalix.Abstractions;
using Nalix.Abstractions.Networking;
using Nalix.Framework.Injection;
using Nalix.Framework.Memory.Buffers;
using Nalix.Hosting;
using Nalix.Network.Connections;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// The hub and buffer pool <c>Startup.Build</c> hands to Nalix must be the ones Carbon's pushes resolve, also when the
/// process builds a second application. Registering another instance disposes the first, and nothing fails to compile.
/// </summary>
[Collection(PacketRegistryTestGroup.Name)]
public sealed class StartupSharedInstanceTests
{
    [Fact]
    public async Task Build_SecondApplicationInTheProcess_KeepsOneHubAndOneBufferPool()
    {
        SessionTransportRegistry firstRegistry = new();
        NetworkApplication first = BuildApplication(firstRegistry);
        await using (first.ConfigureAwait(true))
        {
            await first.ActivateAsync(CancellationToken.None).ConfigureAwait(true);
            IConnectionHub? hub = InstanceManager.Instance.GetExistingInstance<IConnectionHub>();
            IBufferPoolManager? bufferPool = InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>();
            hub.Should().NotBeNull();
            bufferPool.Should().NotBeNull();
            firstRegistry.ResolveHub().Should().BeSameAs(hub);

            SessionTransportRegistry secondRegistry = new();
            NetworkApplication second = BuildApplication(secondRegistry);
            await using (second.ConfigureAwait(true))
            {
                await second.ActivateAsync(CancellationToken.None).ConfigureAwait(true);

                InstanceManager.Instance.GetExistingInstance<IConnectionHub>().Should().BeSameAs(hub);
                InstanceManager.Instance.GetExistingInstance<ConnectionHub>().Should().BeSameAs(hub);
                InstanceManager.Instance.GetExistingInstance<IBufferPoolManager>().Should().BeSameAs(bufferPool);
                InstanceManager.Instance.GetExistingInstance<BufferPoolManager>().Should().BeSameAs(bufferPool);
                secondRegistry.ResolveHub().Should().BeSameAs(hub);

                // A push through the sink reaches a connection held by that hub, which a disposed hub would refuse.
                using SynchronousConnection connection = new(9_000_001UL);
                hub!.RegisterConnection(connection);
                try
                {
                    WorldSinks sink = global::Carbon.Host.Composition.WireStep.CreateSinks(new StreamSender(secondRegistry, NullLogger<StreamSender>.Instance), NullLogger.Instance);
                    sink.Players.SendInventorySlotChangedEvent(connection.ConnectionId, 0, 1U, 1, 100f);

                    connection.Frames.Should().Be(1);
                }
                finally
                {
                    hub.UnregisterConnection(connection);
                }
            }
        }
    }

    private static NetworkApplication BuildApplication(SessionTransportRegistry registry)
    {
        ListenerSettings listeners = new() { TcpPort = FreeTcpPort(), UdpPort = FreeUdpPort(), WebSocketPort = 0 };
        return new TestHostNetwork(listeners, new AccountServices(Substitute.For<IAccountSignIn>(), Substitute.For<IRememberTokens>(), Substitute.For<IAccountRegistration>(), Substitute.For<IAccountCharacters>()), TestWorld.CreateDirectory(new TestSinks(), static dependencies => dependencies), registry).Build();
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

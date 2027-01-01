// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Hosting.Networking;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Nalix.Abstractions.Networking;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class SessionTransportRegistryTests
{
    [Fact]
    public void DisconnectPairedDatagram_WhenUnpaired_FallsBackToHubListConnectionsOnce()
    {
        SessionTransportRegistry registry = new();
        using CountingConnectionHub hub = new();
        registry.AttachHub(hub);

        using SynchronousConnection stream = new(42UL);
        hub.RegisterConnection(stream);

        registry.DisconnectPairedDatagram(42UL);

        _ = hub.ListConnectionsCalls.Should().Be(1);
    }

    [Fact]
    public void HandleConnectionUnregistered_ForStreamConnection_ReturnsTrueAndResolvesLogicalId()
    {
        SessionTransportRegistry registry = new();
        using CountingConnectionHub hub = new();
        registry.AttachHub(hub);

        using SynchronousConnection stream = new(77UL);
        _ = registry.ResolveLogicalConnectionId(stream).Should().Be(77UL);

        bool shouldLeaveWorld = registry.HandleConnectionUnregistered(stream);

        _ = shouldLeaveWorld.Should().BeTrue();
        _ = hub.ListConnectionsCalls.Should().Be(1);
    }

    private sealed class CountingConnectionHub : IConnectionHub
    {
        private readonly Dictionary<ulong, IConnection> _connections = [];

        public int Count => this._connections.Count;

        public int ListConnectionsCalls { get; private set; }

        public event Action<IConnection>? ConnectionUnregistered
        {
            add { }
            remove { }
        }

        public IConnection? GetConnection(ulong id) => this._connections.GetValueOrDefault(id);

        public IConnection? GetConnection(ReadOnlySpan<byte> id) => throw new NotSupportedException();

        public void RegisterConnection(IConnection connection) => this._connections[connection.ConnectionId] = connection;

        public void UnregisterConnection(IConnection connection) => _ = this._connections.Remove(connection.ConnectionId);

        public IReadOnlyCollection<IConnection> ListConnections()
        {
            this.ListConnectionsCalls++;
            return [.. this._connections.Values];
        }

        public IReadOnlyCollection<IConnection> ListConnections(INetworkEndpoint endpoint) => throw new NotSupportedException();

        public string GenerateReport() => throw new NotSupportedException();

        public void WriteReportData(System.Text.Json.Utf8JsonWriter writer) => throw new NotSupportedException();

        public void Dispose()
        {
        }
    }
}

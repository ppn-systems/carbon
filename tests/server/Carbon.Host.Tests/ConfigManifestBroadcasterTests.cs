// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Infrastructure.Config;
using Carbon.Handlers.Session;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Security;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Regression tests for <see cref="ConfigManifestBroadcaster"/> fallback loop over <see cref="IConnectionHub"/>.</summary>
public sealed class ConfigManifestBroadcasterTests
{
    [Fact]
    public async Task BroadcastManifestAsync_WhenHubIsNotBroadcasterAndSendThrows_LogsWarningWithoutNullReference()
    {
        GameConfigStore config = GameConfigStore.CreateEmpty();
        SessionTransportRegistry transports = new();
        RecordingLogger logger = new();
        ConfigManifestBroadcaster broadcaster = new(config, transports, logger, static () => null);

        using SynchronousConnection failingConn = new(42UL, holdSends: true)
        {
            Level = PermissionLevel.USER,
        };
        failingConn.SetAccountId(Guid.NewGuid());

        using SynchronousConnectionHub hub = new();
        hub.RegisterConnection(failingConn);

        Task broadcast = broadcaster.BroadcastManifestAsync(hub);
        _ = failingConn.WaitForPendingSends(1, TimeSpan.FromSeconds(5)).Should().BeTrue();
        failingConn.FailNext(new InvalidOperationException("socket closed"));

        await broadcast.ConfigureAwait(true);

        _ = logger.Warnings.Should().ContainSingle(w => w.Exception is InvalidOperationException);
    }

    [Fact]
    public async Task BroadcastManifestAsync_WhenHubIsNotBroadcaster_PushesOnlyToAuthenticatedConnections()
    {
        GameConfigStore config = GameConfigStore.CreateEmpty();
        SessionTransportRegistry transports = new();
        RecordingLogger logger = new();
        ConfigManifestBroadcaster broadcaster = new(config, transports, logger, static () => null);

        using SynchronousConnection unauth = new(1UL)
        {
            Level = PermissionLevel.NONE,
        };
        using SynchronousConnection auth = new(2UL)
        {
            Level = PermissionLevel.USER,
        };
        auth.SetAccountId(Guid.NewGuid());

        using SynchronousConnectionHub hub = new();
        hub.RegisterConnection(unauth);
        hub.RegisterConnection(auth);

        await broadcaster.BroadcastManifestAsync(hub).ConfigureAwait(true);

        _ = unauth.Frames.Should().Be(0);
        _ = auth.Frames.Should().Be(1);
        _ = logger.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task BroadcastManifestAsync_WhenGroupRegistryHasZeroAuthenticatedMembers_ReturnsEarlyWithoutBroadcasting()
    {
        GameConfigStore config = GameConfigStore.CreateEmpty();
        SessionTransportRegistry transports = new();
        RecordingLogger logger = new();
        IConnectionGroupRegistry groups = Substitute.For<IConnectionGroupRegistry>();
        _ = groups.GetGroupMembers(ConnectionGroupNames.Authenticated).Returns([]);

        ConfigManifestBroadcaster broadcaster = new(config, transports, logger, () => groups);
        using BroadcasterHub hub = new();

        await broadcaster.BroadcastManifestAsync(hub).ConfigureAwait(true);

        _ = hub.BroadcastCalls.Should().Be(0);
        _ = hub.MulticastCalls.Should().Be(0);
        _ = logger.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task BroadcastManifestAsync_WhenGroupHasUnencryptedAuthenticatedMember_RespectsPerConnectionEncryption()
    {
        GameConfigStore config = GameConfigStore.CreateEmpty();
        SessionTransportRegistry transports = new();
        RecordingLogger logger = new();
        using SynchronousConnection authNoEncrypt = new(7UL)
        {
            Level = PermissionLevel.USER,
            Algorithm = CipherSuiteType.None,
        };
        authNoEncrypt.SetAccountId(Guid.NewGuid());

        IConnectionGroupRegistry groups = Substitute.For<IConnectionGroupRegistry>();
        _ = groups.GetGroupMembers(ConnectionGroupNames.Authenticated).Returns([authNoEncrypt]);

        ConfigManifestBroadcaster broadcaster = new(config, transports, logger, () => groups);
        using BroadcasterHub hub = new(authNoEncrypt);

        await broadcaster.BroadcastManifestAsync(hub).ConfigureAwait(true);

        _ = hub.MulticastCalls.Should().Be(1);
        _ = hub.BroadcastCalls.Should().Be(0);
        _ = authNoEncrypt.Frames.Should().Be(1);
        _ = logger.Warnings.Should().BeEmpty();
    }

    [Fact]
    public async Task BroadcastManifestAsync_WhenShutdownTokenCancelled_CancelsCleanlyWithoutWarning()
    {
        GameConfigStore config = GameConfigStore.CreateEmpty();
        SessionTransportRegistry transports = new();
        RecordingLogger logger = new();
        using CancellationTokenSource shutdownCts = new();
        ConfigManifestBroadcaster broadcaster = new(config, transports, logger, static () => null, shutdownCts.Token);

        using SynchronousConnection auth = new(9UL, holdSends: true)
        {
            Level = PermissionLevel.USER,
        };
        auth.SetAccountId(Guid.NewGuid());

        using SynchronousConnectionHub hub = new();
        hub.RegisterConnection(auth);

        Task broadcast = broadcaster.BroadcastManifestAsync(hub);
        _ = auth.WaitForPendingSends(1, TimeSpan.FromSeconds(5)).Should().BeTrue();
        await shutdownCts.CancelAsync().ConfigureAwait(true);
        auth.CancelNext();

        await broadcast.ConfigureAwait(true);

        _ = logger.Warnings.Should().BeEmpty();
    }

    private sealed class BroadcasterHub(params IConnection[] members) : IConnectionHub, IConnectionBroadcaster
    {
        public int BroadcastCalls { get; private set; }
        public int MulticastCalls { get; private set; }
        public int Count => members.Length;
        public event Action<IConnection>? ConnectionUnregistered { add { } remove { } }
        public IConnection? GetConnection(ulong id) => null;
        public IConnection? GetConnection(ReadOnlySpan<byte> id) => null;
        public void RegisterConnection(IConnection connection) { }
        public void UnregisterConnection(IConnection connection) { }
        public IReadOnlyCollection<IConnection> ListConnections() => members;
        public IReadOnlyCollection<IConnection> ListConnections(INetworkEndpoint endpoint) => members;
        public string GenerateReport() => string.Empty;
        public void WriteReportData(System.Text.Json.Utf8JsonWriter writer) { }
        public void Dispose() { }

        Task IConnectionBroadcaster.BroadcastAsync<TState, TSender>(TState state, TSender sender, CancellationToken cancellationToken)
        {
            this.BroadcastCalls++;
            return Task.CompletedTask;
        }

        async Task IConnectionBroadcaster.MulticastAsync<TState, TSender>(IConnectionGroupRegistry registry, string groupName, TState state, TSender sender, CancellationToken cancellationToken)
        {
            this.MulticastCalls++;
            foreach (IConnection member in registry.GetGroupMembers(groupName))
            {
                await sender.SendAsync(member, ref state, cancellationToken).ConfigureAwait(false);
            }
        }

        Task IConnectionBroadcaster.MulticastExceptAsync<TState, TSender>(IConnectionGroupRegistry registry, string groupName, IConnection except, TState state, TSender sender, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BroadcastAsync(ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MulticastAsync(IConnectionGroupRegistry registry, string groupName, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task MulticastExceptAsync(IConnectionGroupRegistry registry, string groupName, IConnection except, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task BroadcastWhereAsync(ReadOnlyMemory<byte> payload, Func<IConnection, bool> predicate, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
            {
                this.Warnings.Add((logLevel, formatter(state, exception), exception));
            }
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.ConfigStore;
using Carbon.Handlers.Session;
using Carbon.Host.Configuration;
using Carbon.Host.Networking;
using Carbon.Host.Tests.Fakes;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Security;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>Regression tests for <see cref="ConfigManifestBroadcaster"/> fallback loop over <see cref="IConnectionHub"/>.</summary>
public sealed class ConfigManifestBroadcasterTests
{
    [Fact]
    public async Task BroadcastManifestAsync_WhenHubIsNotBroadcasterAndSendThrows_LogsWarningWithoutNullReference()
    {
        ConfigRepository config = ConfigRepository.CreateEmpty();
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
        ConfigRepository config = ConfigRepository.CreateEmpty();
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

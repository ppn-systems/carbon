// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Configuration.Launch;
using System;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.S2C;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The interpolation clock runs one way while the same world runs, whichever packet carries the time.</summary>
public sealed class ServerClockTests : IAsyncDisposable
{
    private readonly MultiplayerSession _client = new(new ServerOptions(), new PathOptions());

    public async ValueTask DisposeAsync() => await _client.DisposeAsync().ConfigureAwait(false);

    [Fact]
    public void Environment_WithAnOlderTick_DoesNotSetTheClockBack()
    {
        this.Sync(serverTick: 600UL);
        this.Sync(serverTick: 300UL);

        this.Private<ServerClock>("_clock").Time.Should().Be(20.0);
    }

    [Fact]
    public void Environment_WithANewerTick_MovesTheClockOn()
    {
        this.Sync(serverTick: 300UL);
        this.Sync(serverTick: 600UL);

        this.Private<ServerClock>("_clock").Time.Should().Be(20.0);
    }

    private void Sync(ulong serverTick)
    {
        using WorldEnvironmentSync packet = new() { ServerTick = serverTick };
        this.Private<EnvironmentSession>("_sky").OnWorldEnvironmentSync(packet);
    }

    private T Private<T>(string field) =>
        (T)typeof(MultiplayerSession).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_client)!;
}

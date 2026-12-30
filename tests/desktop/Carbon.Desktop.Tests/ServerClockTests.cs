// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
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

        this._client.Parts.Core.Clock.Time.Should().Be(20.0);
    }

    [Fact]
    public void Environment_WithANewerTick_MovesTheClockOn()
    {
        this.Sync(serverTick: 300UL);
        this.Sync(serverTick: 600UL);

        this._client.Parts.Core.Clock.Time.Should().Be(20.0);
    }

    private void Sync(ulong serverTick)
    {
        using WorldEnvironmentChangedEvent packet = new() { ServerTick = serverTick };
        this._client.Parts.Scene.Sky.OnWorldEnvironmentChangedEvent(packet);
    }

}

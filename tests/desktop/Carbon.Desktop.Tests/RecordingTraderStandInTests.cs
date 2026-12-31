// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.World.Economy.Trading;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A window holds the trader from the moment it is built, so the stand-in refuses the call and not the read.</summary>
public sealed class RecordingTraderStandInTests : IAsyncDisposable
{
    private readonly RecordingWorldSession _session = new();

    public ValueTask DisposeAsync() => _session.DisposeAsync();

    [Fact]
    public void Trader_CalledBeforeAWorld_Fails()
    {
        ITraderSession trading = _session.Trading;

        Action open = () => _ = trading.TryOpen(1UL);
        Action read = () => _ = trading.ActiveTrader;

        open.Should().Throw<NotSupportedException>();
        read.Should().Throw<NotSupportedException>();
        _session.Commands.Should().BeEmpty();
    }
}

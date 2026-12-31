// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Wire;
using Carbon.Desktop.Abstractions.Discovery;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The server screen draws the rows it took, whatever is heard while it draws them (ADR-203 D11).</summary>
[Collection("GameText")]
public sealed class ServerSelectNearbyDrawTests : IDisposable
{
    private static readonly LanWorld s_valley = new("Valley", "192.168.1.20", 40000, 2, 8, WireProtocol.Version);
    private static readonly LanWorld s_harbour = new("Harbour", "192.168.1.30", 40000, 1, 8, WireProtocol.Version);

    private readonly FakeLanWorldWatch _watch = new();
    private readonly MenuRecordStage _stage;

    public ServerSelectNearbyDrawTests()
    {
        _ = GameText.Initialize("en");
        _stage = new MenuRecordStage(1280, 720, servers: 1, worlds: 0);
        _stage.Flow.Servers.Nearby = _watch;
    }

    public void Dispose()
    {
        _stage.Dispose();
        _watch.Dispose();
    }

    [Fact]
    public void AWorld_GoingBetweenUpdateAndDraw_LeavesNoRowPastTheList()
    {
        _watch.Heard = [s_valley, s_harbour];
        MenuScene scene = _stage.Open("servers");

        // The next look at the watch is the drawing's first; every look after it has a row less.
        _watch.LosesLast = true;
        Action draw = () => _stage.Picture(scene);

        draw.Should().NotThrow();
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using FluentAssertions;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary><c>/trust</c> is answered also when the connection drops under it.</summary>
[Collection("GameText")]
public sealed class TrustDropTests
{
    [Fact]
    public async Task Trust_OverADroppedConnection_SaysItFailed()
    {
        MultiplayerSession client = new(new DesktopOptions());
        await using ConfiguredAsyncDisposable scope = client.ConfigureAwait(false);
        BuildingSession building = (BuildingSession)typeof(MultiplayerSession)
            .GetField("_building", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(client)!;
        TcpSession dropped = new(new TransportOptions { Address = "127.0.0.1", Port = 1 }, null);
        await using ConfiguredAsyncDisposable connection = dropped.ConfigureAwait(false);

        await building.UpdateBuildPermissionAsync(dropped, "Bo", allow: true);
        List<HudNotice> notices = [];
        client.DrainHudNotifications(notices);

        notices.Should().Equal(HudNotice.Warning(GameText.Get("build.trust.failed")));
    }
}

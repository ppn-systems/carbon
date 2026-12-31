// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.World.Building;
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
        SessionFeedback feedback = new(new Lock());
        TcpSession dropped = new(new TransportOptions { Address = "127.0.0.1", Port = 1 }, null);
        await using ConfiguredAsyncDisposable connection = dropped.ConfigureAwait(false);

        await new BuildPermissionRequest(feedback).SendAsync(dropped, "Bo", allow: true);
        List<HudNotice> notices = [.. feedback.Notices];

        notices.Should().Equal(HudNotice.Warning(GameText.Get("build.trust.failed")));
    }
}

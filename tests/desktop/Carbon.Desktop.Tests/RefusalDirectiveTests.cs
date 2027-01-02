// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.App.Abstractions.Hud;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Networking.Session;
using Carbon.Contracts.Adventures;
using Carbon.Contracts.Maps;
using FluentAssertions;
using Nalix.Abstractions.Networking.Protocols;
using Nalix.Codec.ProtocolFrames;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A press nobody waits for, refused as too fast, says so.</summary>
public sealed class RefusalDirectiveTests
{
    [Theory]
    [InlineData(AdventureOpCode.StartNextTowerFloor)]
    [InlineData(MapOpCode.PrayAtShrine)]
    public void OnDirective_APressRefusedAsTooFast_GivesOneNotice(ushort opCode)
    {
        List<HudNotice> shown = [];
        RefusalNotices notices = new(shown.Add, static () => 0L);
        using Directive refused = new() { Reason = ProtocolReason.RATE_LIMITED, Arg0 = opCode };

        notices.OnDirective(refused);
        notices.OnDirective(refused);

        shown.Should().Equal(HudNotice.Warning(GameText.Get("net.rate_limited")));
    }
}

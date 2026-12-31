// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Audio.Voices.Combat;
using Carbon.Maps.Props;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class WreckVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Impact_TooWeakATool_IsRefusedToItsOwnerOnly(bool own, int sounds)
    {
        PropImpactEvent blocked = new(2, 3, Vector2.Zero, MapPropKind.IronVein, PropCategory.Mineral, 0f, 100f, 100f, 2, false, WasTierBlocked: true);

        new WreckVoice(_stage.Audio).Impact(in blocked, own);

        _stage.Heard().Should().HaveCount(sounds);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

public sealed class SheetVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Theory]
    [InlineData(VfxClipId.ChargeUpSmall, "boss_telegraph")]
    [InlineData(VfxClipId.ImpactBlueSmall, null)]
    public void Appeared_AWarningIsHeard_AndAPlainImpactIsNot(VfxClipId clip, string? file)
    {
        new SheetVoice(_stage.Audio).Appeared(new WorldVfxEvent(clip, Vector2.Zero));

        _stage.Heard().Should().Equal(file is null ? [] : [file]);
    }
}

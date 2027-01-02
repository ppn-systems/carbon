// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Audio.Voices.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Voices;

/// <summary>A charge is heard to start burning and to go off, once each.</summary>
public sealed class ChargeVoiceTests
{
    private readonly VoiceStage _stage = new();

    [Fact]
    public void ACharge_SoundsItsFuseOnce_ThenItsBlastOnce()
    {
        ChargeVoice voice = new(_stage.Audio);

        voice.Update(Seen(age: 0.1f));
        _stage.Heard().Should().ContainSingle();
        voice.Update(Seen(age: 1.5f));
        _stage.Heard().Should().BeEmpty();
        voice.Update(Seen(age: 3.05f));
        _stage.Heard().Should().ContainSingle();
        voice.Update(Seen(age: 3.2f));
        _stage.Heard().Should().BeEmpty();
    }

    [Fact]
    public void AChargeFirstSeenLongAfterItsBlast_IsNotHeard()
    {
        ChargeVoice voice = new(_stage.Audio);

        voice.Update(Seen(age: 5f));

        _stage.Heard().Should().BeEmpty();
    }

    private static ChargeView[] Seen(float age) => [new ChargeView(1U, Vector2.Zero, Vector2.Zero, 2f, age, 3f)];
}

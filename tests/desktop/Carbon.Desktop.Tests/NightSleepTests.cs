// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Contracts.Maps.Days;
using Carbon.Contracts.Maps.Days.S2C;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Input;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Hud.Status.Sleep;
using Carbon.Desktop.Input;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Sleeping until dawn on the client (ADR-200): what the server says, the key, and the dark.</summary>
public sealed class NightSleepTests : IDisposable
{
    private const float Frame = 1f / 60f;

    private readonly RecordingWorldSession _session = new();

    public void Dispose() => _session.DisposeAsync().AsTask().GetAwaiter().GetResult();

    [Fact]
    public void Session_FollowsWhatTheServerSays_AndForgetsItWithTheWorld()
    {
        NightSleepSession session = new(static () => null);

        using NightSleepChangedEvent offer = new() { State = NightSleepState.Offered };

        session.OnNightSleepChangedEvent(offer);
        NightSleepView offered = session.Night;
        session.TrySleep().Should().BeFalse("there is no connection to ask over");
        session.Reset();

        offered.State.Should().Be(NightSleepState.Offered);
        session.Night.State.Should().Be(NightSleepState.None);
        session.Night.Serial.Should().NotBe(offered.Serial);
    }

    [Theory]
    [InlineData(NightSleepState.Offered, 1)]
    [InlineData(NightSleepState.Hunted, 0)]
    [InlineData(NightSleepState.None, 0)]
    public void InteractKey_AsksToSleep_OnlyWhenTheNightIsOffered(NightSleepState state, int asks)
    {
        _session.Night = new NightSleepView(1U, state);
        InteractionKeys keys = new(_session, _session, new InteractionController(_session), new RecordingWindows());

        keys.Handle(default(DesktopInputFrame) with { InteractOrPickupPressed = true }, default);

        _session.SleepAsks.Should().Be(asks);
    }

    [Theory]
    [InlineData(false, 0.9f)]
    [InlineData(true, 0.2f)]
    public void Fade_DarkensWhileDozing_AndBrightensOnTheMorning(bool reduceMotion, float seconds)
    {
        NightFade fade = new();
        NightSleepView dozing = new(1U, NightSleepState.Dozing);

        Run(fade, dozing, Frame, reduceMotion);
        fade.Darkness.Should().BeInRange(0f, 0.5f, "it darkens, not at once");
        Run(fade, dozing, seconds, reduceMotion);
        fade.Darkness.Should().Be(1f);

        NightSleepView morning = new(2U, NightSleepState.Morning);
        Run(fade, morning, Frame, reduceMotion);
        fade.Darkness.Should().Be(1f, "the light changes unseen");
        fade.IsMorning.Should().BeTrue();
        Run(fade, morning, 0.3f + seconds + 0.1f, reduceMotion);
        fade.Darkness.Should().Be(0f);
    }

    [Fact]
    public void Fade_OfABrokenSleep_BrightensAtOnce()
    {
        NightFade fade = new();
        Run(fade, new NightSleepView(1U, NightSleepState.Dozing), 1f, reduceMotion: false);

        Run(fade, new NightSleepView(2U, NightSleepState.Broken), 0.2f, reduceMotion: false);

        fade.Darkness.Should().BeLessThan(1f);
        fade.IsMorning.Should().BeFalse();
    }

    [Theory]
    [InlineData("en")]
    [InlineData("vi")]
    public void EveryStateWithALine_HasItsWords(string language)
    {
        string words = File.ReadAllText(Path.Combine(RepositoryPaths.Root, "resources", "localization", language + ".ini"));

        foreach (NightSleepState state in Enum.GetValues<NightSleepState>())
        {
            if (NightSleepWidget.LabelKey(state) is { } key)
            {
                words.Should().Contain("\n" + key["sleep.".Length..] + " = ", $"{state} is shown as {key}");
            }
        }
    }

    private static void Run(NightFade fade, NightSleepView night, float seconds, bool reduceMotion)
    {
        for (float run = 0f; run < seconds - (Frame * 0.5f); run += Frame)
        {
            fade.Step(in night, Frame, reduceMotion);
        }
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Vitals;
using Carbon.Contracts.Maps.Environment;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the HUD's doubles answer about the sky, the needs and the waits of skills (prompt 326, task 4).</summary>
public sealed class DoubleViewsTests
{
    [Fact]
    public async Task SubstituteWorld_ConfiguredWithNothing_AnswersNothing()
    {
        SubstituteWorldSession session = new();
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(false);
        IWorldTerrainView terrain = session;
        IWorldCombatView combat = session;

        (terrain.Sky.TimeHour, terrain.Sky.IsNight, terrain.Sky.Weather, terrain.Sky.RainIntensity)
            .Should().Be((null, null, null, null));
        (terrain.Sky.DayNumber, terrain.Sky.MoonPhase, terrain.Sky.NightEvent, terrain.Sky.NightEventPhase)
            .Should().Be((null, null, NightEventKind.None, NightEventPhase.None));
        (combat.Needs.Food, combat.Needs.MaxFood, combat.Needs.HungerState, combat.Needs.FoodPoisoned, combat.Needs.EatProgress)
            .Should().Be((0f, 0f, 0, false, 0f));
        (combat.Needs.Rest, combat.Needs.MaxRest, combat.Needs.RestState, combat.Needs.RestMode)
            .Should().Be((0f, 0f, 0, RestMode.None));
        (combat.Waits.Cooldown(1), combat.Waits.LockRemaining, combat.Waits.LockDuration).Should().Be((0f, 0f, 0f));
    }

    [Fact]
    public async Task RecordingWorld_AnswersTheDayAndRefusesTheNeedsAndWaits()
    {
        RecordingWorldSession session = new() { DayNumber = 4 };
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(false);

        (session.Sky.TimeHour, session.Sky.IsNight, session.Sky.Weather, session.Sky.RainIntensity)
            .Should().Be((null, null, null, null));
        (session.Sky.DayNumber, session.Sky.MoonPhase, session.Sky.NightEvent, session.Sky.NightEventPhase)
            .Should().Be((4, null, NightEventKind.None, NightEventPhase.None));
        Action[] needs =
        [
            () => _ = session.Needs.Food, () => _ = session.Needs.MaxFood, () => _ = session.Needs.HungerState,
            () => _ = session.Needs.FoodPoisoned, () => _ = session.Needs.EatProgress, () => _ = session.Needs.Rest,
            () => _ = session.Needs.MaxRest, () => _ = session.Needs.RestState, () => _ = session.Needs.RestMode,
            () => _ = session.Waits.Cooldown(1),
        ];
        foreach (Action read in needs)
        {
            read.Should().Throw<NotSupportedException>();
        }

        (session.Waits.LockRemaining, session.Waits.LockDuration).Should().Be((0f, 0f));
    }
}

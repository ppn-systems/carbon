// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Maps;
using Carbon.Desktop.Abstractions.World;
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

        (terrain.AuthoritativeTimeHour, terrain.AuthoritativeIsNight, terrain.AuthoritativeWeather, terrain.AuthoritativeRainIntensity)
            .Should().Be((null, null, null, null));
        (terrain.AuthoritativeDayNumber, terrain.AuthoritativeMoonPhase, terrain.AuthoritativeNightEvent, terrain.AuthoritativeNightEventPhase)
            .Should().Be((null, null, NightEventKind.None, NightEventPhase.None));
        (combat.LocalPlayerFood, combat.LocalPlayerMaxFood, combat.LocalPlayerHungerState, combat.LocalPlayerFoodPoisoned, combat.LocalPlayerEatProgress)
            .Should().Be((0f, 0f, 0, false, 0f));
        (combat.LocalPlayerRest, combat.LocalPlayerMaxRest, combat.LocalPlayerRestState, combat.LocalPlayerRestMode)
            .Should().Be((0f, 0f, 0, RestMode.None));
        (combat.GetSkillCooldown(1), combat.SkillActionLockRemaining, combat.SkillActionLockDuration).Should().Be((0f, 0f, 0f));
    }

    [Fact]
    public async Task RecordingWorld_AnswersTheDayAndRefusesTheNeedsAndWaits()
    {
        RecordingWorldSession session = new() { AuthoritativeDayNumber = 4 };
        await using ConfiguredAsyncDisposable disposal = session.ConfigureAwait(false);
        IWorldTerrainView terrain = session;
        IWorldCombatView combat = session;

        (terrain.AuthoritativeTimeHour, terrain.AuthoritativeIsNight, terrain.AuthoritativeWeather, terrain.AuthoritativeRainIntensity)
            .Should().Be((null, null, null, null));
        (terrain.AuthoritativeDayNumber, terrain.AuthoritativeMoonPhase, terrain.AuthoritativeNightEvent, terrain.AuthoritativeNightEventPhase)
            .Should().Be((4, null, NightEventKind.None, NightEventPhase.None));
        Action[] needs =
        [
            () => _ = combat.LocalPlayerFood, () => _ = combat.LocalPlayerMaxFood, () => _ = combat.LocalPlayerHungerState,
            () => _ = combat.LocalPlayerFoodPoisoned, () => _ = combat.LocalPlayerEatProgress, () => _ = combat.LocalPlayerRest,
            () => _ = combat.LocalPlayerMaxRest, () => _ = combat.LocalPlayerRestState, () => _ = combat.LocalPlayerRestMode,
            () => _ = combat.GetSkillCooldown(1),
        ];
        foreach (Action read in needs)
        {
            read.Should().Throw<NotSupportedException>();
        }

        (combat.SkillActionLockRemaining, combat.SkillActionLockDuration).Should().Be((0f, 0f));
    }
}

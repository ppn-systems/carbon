// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Carbon.Contracts.Maps.Environment;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Contracts.Maps.Farming;
using Carbon.Contracts.Maps.Farming.S2C;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Economy;
using Carbon.Maps.Farming;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The client counts its plots by the schedule's rain, not by the weather it shows (ADR-117).</summary>
public sealed class ScheduledRainTests
{
    private static readonly FarmingRules s_rules = FarmingRules.LoadFromJson(
        File.ReadAllText(Path.Combine(GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!, "farming.json")));

    [Theory]
    [InlineData(WeatherKind.Rain, false)]
    [InlineData(WeatherKind.Clear, true)]
    public void Plots_UnderASetWeather_AreWateredByTheSchedule(WeatherKind shown, bool rains)
    {
        FarmingSession farming = new(Outbox.Offline, new SessionFeedback(new Lock()), static (_, _, _) => { });
        EnvironmentSession sky = new(new ServerClock(), new Lock(), farming, () => true);
        using WorldEnvironmentChangedEvent packet = new() { Weather = shown, ScheduleRains = rains };

        farming.Plots.Rules = s_rules;
        using FarmPlotsChangedEvent plot = new()
        {
            Plots = [new FarmPlotWire { TileX = 1, TileY = 2, Crop = CropKind.Wheat }],
        };
        farming.OnPlotSync(plot);

        sky.OnWorldEnvironmentChangedEvent(packet);

        farming.Plots.TryGet(1, 2, Stopwatch.GetElapsedTime(0).TotalSeconds, out FarmPlotView view).Should().BeTrue();
        view.Rained.Should().Be(rains);
        sky.Weather.Should().Be(shown);
    }
}

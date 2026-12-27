// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Attacks.S2C;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Simulation.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A blow on somebody the client does not see is shown nowhere: not over the own hero.</summary>
public sealed class UnseenBlowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_blow_on_a_figure_out_of_sight_shows_nothing_over_the_hero(bool killing)
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.ReplicatedWorld.Simulation = new WorldSimulation(tickRate: 30);

        using CombatHitEvent hit = new() { AttackerNetworkId = 5UL, DefenderNetworkId = 700UL, Damage = 12f, IsKilled = killing };
        session.Feature<CombatHitSession>().OnCombatHitEvent(hit);

        List<CombatFeedbackEvent> numbers = [];
        List<StrikeImpactEvent> impacts = [];
        session.Events.DrainCombatEvents(numbers);
        session.Events.DrainStrikeImpactEvents(impacts);
        numbers.Should().BeEmpty();
        impacts.Should().BeEmpty();
        await session.DisposeAsync().ConfigureAwait(true);
    }
}

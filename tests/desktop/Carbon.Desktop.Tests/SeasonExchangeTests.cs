// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Common.Seasons;
using Carbon.Contracts.Maps.Environment.S2C;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Networking.Activities;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The keeper's answer belongs to the season that asked (ADR-109).</summary>
public sealed class SeasonExchangeTests
{
    // Asked while offline, the answer comes at once and counts as done; the season changes between the question and the answer.
    private Action<SeasonSession>? _meanwhile;
    private readonly SeasonSession _season;

    public SeasonExchangeTests() => _season = new SeasonSession(
        () =>
        {
            _meanwhile?.Invoke(_season!);
            return null;
        },
        new SyncedItemCatalog());

    [Fact]
    public void Answer_WithinTheSameSeason_SaysWhatHappened()
    {
        Status(_season, SeasonKind.Tet, 100L);
        _meanwhile = static season => Status(season, SeasonKind.Tet, 100L);

        _season.TryExchange(7UL, 1).Should().BeTrue();

        _season.View.MessageKey.Should().Be("season.shop.done");
        _season.View.Answer.Should().Be(1);
    }

    [Fact]
    public void Answer_AfterTheSeasonWasReplaced_IsDropped()
    {
        Status(_season, SeasonKind.Tet, 100L);
        _meanwhile = static season => Status(season, SeasonKind.HungKings, 200L);

        _season.TryExchange(7UL, 1).Should().BeTrue();

        _season.View.Season.Should().Be(SeasonKind.HungKings);
        _season.View.MessageKey.Should().BeNull();
        _season.View.Answer.Should().Be(0);
    }

    [Fact]
    public void Answer_AfterAReset_IsDropped()
    {
        Status(_season, SeasonKind.Tet, 100L);
        _meanwhile = static season => season.Reset();

        _season.TryExchange(7UL, 1).Should().BeTrue();

        _season.View.Should().Be(default(Carbon.Desktop.Abstractions.World.Activities.SeasonView));
    }

    private static void Status(SeasonSession season, SeasonKind kind, long endsAt)
    {
        using SeasonChangedEvent push = new() { Season = kind, EndsAtUnixMs = endsAt * 1000L };
        season.OnStatus(push);
    }
}

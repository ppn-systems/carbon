// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Localization.Text;
using Carbon.Desktop.Hud.Social;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A day is written as the language writes it (ADR-141).</summary>
[Collection("GameText")]
public sealed class WrittenDayTests : IDisposable
{
    // Noon, so the day is the same in the zone of every machine within eleven hours of it.
    private static readonly long s_founded = new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();

    [Theory]
    [InlineData("en", "2026-12-26")]
    [InlineData("vi", "26/12/2026")]
    public void A_founding_day_follows_the_language(string language, string expected)
    {
        _ = GameText.Initialize(language);

        SocialTimeFormatter.FormatFoundedDate(s_founded).Should().Be(expected);
    }

    // The list of worlds writes the day by the same rule and adds the hour.
    [Theory]
    [InlineData("en", "2026-12-26 09:05")]
    [InlineData("vi", "26/12/2026 09:05")]
    public void A_day_with_its_hour_follows_the_language(string language, string expected)
    {
        _ = GameText.Initialize(language);

        DurationTextFormatter.DayAndTime(new DateTimeOffset(2026, 12, 26, 9, 5, 0, TimeSpan.Zero)).Should().Be(expected);
    }

    public void Dispose() => _ = GameText.Initialize("en");
}

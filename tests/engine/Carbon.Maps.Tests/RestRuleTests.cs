// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building.Beds;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>Who may rest (ADR-206 D1).</summary>
public sealed class RestRuleTests
{
    [Theory]
    [InlineData("skyhaven", false, false, false, false, true)]
    [InlineData("warfield", false, false, false, false, true)]
    [InlineData("tower", false, false, false, false, false)]
    [InlineData("rift", false, false, false, false, false)]
    [InlineData("skyhaven", true, false, false, false, false)]
    [InlineData("skyhaven", false, true, false, false, false)]
    [InlineData("skyhaven", false, false, true, false, false)]
    [InlineData("skyhaven", false, false, false, true, false)]
    public void Allows_OnlyOneWhoStandsOnTheirOwnFeetOutsideAnArena(
        string generator, bool swimming, bool aboard, bool riding, bool flying, bool allowed) =>
        RestRule.Allows(new RestCircumstances(generator, swimming, aboard, riding, flying)).Should().Be(allowed);
}

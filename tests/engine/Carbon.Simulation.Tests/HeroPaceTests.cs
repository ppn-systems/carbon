// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Simulation.ECS.Systems;
using FluentAssertions;
using Xunit;

namespace Carbon.Simulation.Tests;

/// <summary>
/// The pace of a hero, held against what the formula gave that stood in the client and in the server (prompt 345): the
/// same bits, so a predicted step is the server's step.
/// </summary>
public sealed class HeroPaceTests
{
    [Theory]
    [InlineData(false, false, 0f, 117.80999755859375f)] // walk
    [InlineData(false, true, 0f, 196.34999084472656f)] // sprint
    [InlineData(false, false, 1.6f, 188.4960174560547f)] // the saddle multiplies the walk
    [InlineData(false, true, 1.6f, 196.34999084472656f)] // a sprint takes no notice of a mount
    [InlineData(true, false, 1.6f, 284.7074890136719f)] // flight takes none either
    [InlineData(true, true, 0f, 363.24749755859375f)]
    public void Speed_EveryPace_GivesTheNumberOfTheOldFormula(bool flying, bool sprinting, float mountSpeed, float expected) =>
        HeroPace.Speed(flying, sprinting, mountSpeed, statsScale: 1.1f, creative: false, needsScale: 0.85f, statusScale: 0.7f).Should().Be(expected);

    [Fact]
    public void Speed_Creative_IsNotSlowedByNeeds() =>
        HeroPace.Speed(flying: false, sprinting: false, mountSpeed: 0f, statsScale: 1.1f, creative: true, needsScale: 0.85f, statusScale: 0.7f)
            .Should().Be(HeroPace.Speed(flying: false, sprinting: false, mountSpeed: 0f, statsScale: 1.1f, creative: false, needsScale: 1f, statusScale: 0.7f));

    [Fact]
    public void Speed_HeldStill_IsNothing() =>
        HeroPace.Speed(flying: false, sprinting: false, mountSpeed: 1.6f, statsScale: 1.1f, creative: false, needsScale: 0.85f, statusScale: 0f)
            .Should().Be(0f);
}

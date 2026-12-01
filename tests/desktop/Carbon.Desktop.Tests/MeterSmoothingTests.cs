// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Hud.Inventory;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Eased vitals meter fills and ghost trails (HUD smooth vitals).</summary>
public sealed class MeterSmoothingTests
{
    [Fact]
    public void Approach_AfterOneTimeConstant_Covers63Percent()
    {
        float result = MeterSmoothing.Approach(1f, 0f, 0.08f);

        result.Should().BeApproximately(0.368f, 0.01f);
    }

    [Fact]
    public void Approach_ZeroFrameDt_ReturnsCurrent()
    {
        float result = MeterSmoothing.Approach(0.7f, 0f, 0f);

        result.Should().Be(0.7f);
    }

    [Fact]
    public void Approach_TinyDifference_SnapsToTarget()
    {
        float result = MeterSmoothing.Approach(0.5005f, 0.5f, 0.016f);

        result.Should().Be(0.5f);
    }

    [Fact]
    public void VitalsDisplay_FirstStep_InitialisesToTrueValues()
    {
        VitalsDisplayState state = new();
        VitalsRatios target = new(Hp: 0.25f, Mp: 0.5f, Stamina: 0.75f, Food: 0.1f, Rest: 0.9f);

        state.Step(target, 0.016f);

        state.Hp.Should().Be(0.25f);
        state.HpGhost.Should().Be(0.25f);
        state.Mp.Should().Be(0.5f);
        state.MpGhost.Should().Be(0.5f);
        state.Stamina.Should().Be(0.75f);
        state.StaminaGhost.Should().Be(0.75f);
        state.Food.Should().Be(0.1f);
        state.Rest.Should().Be(0.9f);
    }

    [Fact]
    public void VitalsDisplay_ManaDrop_GhostStaysAboveFill()
    {
        VitalsDisplayState state = new();
        state.Reset(new VitalsRatios(Hp: 1f, Mp: 1f, Stamina: 1f, Food: 1f, Rest: 1f));

        state.Step(new VitalsRatios(Hp: 1f, Mp: 0.5f, Stamina: 1f, Food: 1f, Rest: 1f), 0.016f);

        state.MpGhost.Should().BeGreaterThan(state.Mp);
        state.Mp.Should().BeGreaterThan(0.5f);
    }
}

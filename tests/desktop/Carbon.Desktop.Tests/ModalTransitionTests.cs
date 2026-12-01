// Copyright (c) 2026 PPN Systems. All rights reserved.

using FluentAssertions;
using Carbon.Contracts.Common;
using Carbon.Desktop.Rendering.Hud;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class ModalTransitionTests
{
    [Fact]
    public void Step_OpenFor160ms_ReachesFullProgress()
    {
        ModalTransition transition = new();

        transition.Step(wantOpen: true, frameDt: 0.16f);

        transition.Progress.Should().Be(1f);
        transition.Alpha.Should().Be(1f);
        transition.Scale.Should().Be(1f);
    }

    [Fact]
    public void Step_OpenFor80ms_IsPartialAndEasedOut()
    {
        ModalTransition transition = new();

        transition.Step(wantOpen: true, frameDt: 0.08f);

        transition.Progress.Should().BeGreaterThan(0f).And.BeLessThan(1f);
        transition.Alpha.Should().BeGreaterThan(transition.Progress);
    }

    [Fact]
    public void Step_CloseFor120msFromOpen_BecomesInvisible()
    {
        ModalTransition transition = new();
        transition.Step(wantOpen: true, frameDt: 0.16f);

        transition.Step(wantOpen: false, frameDt: 0.12f);

        transition.IsVisible.Should().BeFalse();
        transition.Progress.Should().Be(0f);
    }

    [Fact]
    public void Step_LargeFrameDt_ClampsToRange()
    {
        ModalTransition transition = new();

        transition.Step(wantOpen: true, frameDt: 5f);

        transition.Progress.Should().Be(1f);
    }

    [Fact]
    public void Step_CloseMidOpen_KeepsAlphaContinuous()
    {
        ModalTransition transition = new();
        transition.Step(wantOpen: true, frameDt: 0.08f);
        float alphaBeforeReverse = transition.Alpha;

        transition.Step(wantOpen: false, frameDt: 0f);

        transition.Alpha.Should().BeApproximately(alphaBeforeReverse, 0.0001f);
    }

    [Fact]
    public void Step_CloseMidOpenFor30ms_StaysVisibleWithAlphaInRange()
    {
        ModalTransition transition = new();
        transition.Step(wantOpen: true, frameDt: 0.08f);

        transition.Step(wantOpen: false, frameDt: 0.03f);

        transition.IsVisible.Should().BeTrue();
        transition.Alpha.Should().BeInRange(0f, 1f);
    }

    [Fact]
    public void ScaleAlpha_AtZeroFade_IsZero() =>
        ModalTransition.ScaleAlpha(150, 0f).Should().Be(0);

    [Fact]
    public void ScaleAlpha_AtFullFade_IsBaseAlpha() =>
        ModalTransition.ScaleAlpha(150, 1f).Should().Be(150);

    [Fact]
    public void DisplayedRepair_AfterCloseWhileAnimating_KeepsSnapshotOpen()
    {
        HudUiState state = new();
        state.Repair.Open(RepairVenue.Station);
        state.StepModalTransition(0.05f);

        state.Repair.Close();

        state.Repair.IsOpen.Should().BeFalse();
        state.ModalTransition.IsVisible.Should().BeTrue();
        state.DisplayedRepair.IsOpen.Should().BeTrue();
    }

    [Fact]
    public void Scale_AtZeroProgress_Is092()
    {
        ModalTransition transition = new();

        transition.Scale.Should().BeApproximately(0.92f, 0.0001f);
    }
}

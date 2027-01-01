// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Hud.Common;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.VectorArt;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.OpenGL.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class ModalTransitionTests
{
    [Fact]
    public void Step_OpenFor180ms_ReachesFullProgress()
    {
        ModalTransition transition = new();

        transition.Step(wantOpen: true, frameDt: 0.18f);

        transition.Progress.Should().Be(1f);
        transition.Alpha.Should().Be(1f);
        transition.Offset.Should().BeApproximately(0f, 1e-4f);
        transition.Veil.Should().Be(0f);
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
    public void Step_CloseFor110msFromOpen_BecomesInvisible()
    {
        ModalTransition transition = new();
        transition.Step(wantOpen: true, frameDt: 0.18f);

        transition.Step(wantOpen: false, frameDt: 0.11f);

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
        using HudOverlayRenderer hud = new(QuietWorld.Session(), Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>(), state);
        hud.RepairWindow.Open(RepairVenue.Station);
        state.Windows.Step(0.05f);

        state.Windows.Close(hud.RepairWindow);
        state.Windows.Step(0.01f);

        hud.RepairWindow.IsOpen.Should().BeFalse();
        state.Windows.Transition.IsVisible.Should().BeTrue();
        state.Windows.Displayed.Should().BeSameAs(hud.RepairWindow);
    }

    [Fact]
    public void Offset_Opening_RisesFromBelowAndPassesItsPlace()
    {
        ModalTransition transition = new();
        transition.Step(wantOpen: true, frameDt: 0f);
        transition.Offset.Should().BeApproximately(16f, 1e-4f);
        transition.Veil.Should().Be(1f);

        transition.Step(wantOpen: true, frameDt: 0.12f);

        transition.Offset.Should().BeLessThan(0f, "ease-out-back passes the target before it settles");
    }

    [Fact]
    public void Offset_Closing_DropsTowardsTen()
    {
        ModalTransition transition = new();
        transition.Step(wantOpen: true, frameDt: 0.18f);

        transition.Step(wantOpen: false, frameDt: 0.1f);

        transition.Offset.Should().BeGreaterThan(6f).And.BeLessThan(10f);
        transition.Veil.Should().BeGreaterThan(0.8f);
    }

    [Fact]
    public void Veil_Opening_IsGoneAfter140ms()
    {
        ModalTransition transition = new();

        transition.Step(wantOpen: true, frameDt: 0.07f);
        transition.Veil.Should().BeApproximately(0.5f, 0.01f);
        transition.Step(wantOpen: true, frameDt: 0.07f);

        transition.Veil.Should().BeApproximately(0f, 0.001f);
    }

    [Fact]
    public void Offset_ReduceMotion_IsOnTheTargetFromTheFirstStep()
    {
        ModalTransition transition = new() { ReduceMotion = true };

        transition.Step(wantOpen: true, frameDt: 0.001f);

        transition.Offset.Should().Be(0f);
        transition.Veil.Should().BeGreaterThan(0.9f, "the veil still fades");
        transition.Step(wantOpen: false, frameDt: 0.05f);
        transition.Offset.Should().Be(0f);
    }
}

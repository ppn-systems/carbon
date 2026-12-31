// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;
using Carbon.Desktop.Rendering.Overlays;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The news of a gain is not written across the plate over a catch held up (ADR-209).</summary>
public sealed class CatchPlateNewsTests
{
    private static readonly RectangleF s_plate = new(100f, 100f, 80f, 40f);

    [Fact]
    public void NewsOfNobody_GivesWayToThePlate()
    {
        FloatingCombatText news = new(Vector2.Zero, "+1 Carp", ColorRgba.White, CombatTextKind.Heal);
        RectangleF across = new(120f, 130f, 40f, 16f);
        RectangleF clear = new(120f, 150f, 40f, 16f);

        CombatTextRenderer.IsUnderCatch(in news, in across, in s_plate).Should().BeTrue();
        CombatTextRenderer.IsUnderCatch(in news, in clear, in s_plate).Should().BeFalse();
        CombatTextRenderer.IsUnderCatch(in news, in across, default).Should().BeFalse("no catch is held up");
    }

    [Fact]
    public void ANumberOfABody_IsStillWritten()
    {
        FloatingCombatText blow = new(Vector2.Zero, "-7", ColorRgba.White, CombatTextKind.Dealt, TargetNetworkId: 9UL);
        RectangleF across = new(120f, 130f, 40f, 16f);

        CombatTextRenderer.IsUnderCatch(in blow, in across, in s_plate).Should().BeFalse();
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Ui.Skin;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The shared easing curves (docs/art/look.md rule 8).</summary>
public sealed class UiMotionTests
{
    [Fact]
    public void Curves_AtTheEnds_AreZeroAndOne()
    {
        foreach (Func<float, float> curve in new Func<float, float>[] { UiMotion.EaseOutCubic, UiMotion.EaseInCubic, static t => UiMotion.EaseOutBack(t) })
        {
            curve(-1f).Should().BeApproximately(0f, 1e-5f);
            curve(0f).Should().BeApproximately(0f, 1e-5f);
            curve(1f).Should().BeApproximately(1f, 1e-5f);
            curve(2f).Should().BeApproximately(1f, 1e-5f);
        }
    }

    [Fact]
    public void Cubics_AtHalfway_MoveFastAndSlow()
    {
        UiMotion.EaseOutCubic(0.5f).Should().BeApproximately(0.875f, 1e-5f);
        UiMotion.EaseInCubic(0.5f).Should().BeApproximately(0.125f, 1e-5f);
    }

    [Fact]
    public void EaseOutBack_WithItsDefault_PassesTheTargetBeforeItSettles()
    {
        // 1 + 2.4 * (-0.5)^3 + 1.4 * (-0.5)^2
        UiMotion.EaseOutBack(0.5f).Should().BeApproximately(1.05f, 1e-5f);
        UiMotion.EaseOutBack(0.5f, 0f).Should().BeApproximately(UiMotion.EaseOutCubic(0.5f), 1e-5f);
    }
}

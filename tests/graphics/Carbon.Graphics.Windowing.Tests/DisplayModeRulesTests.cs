// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;
using FluentAssertions;
using Xunit;

namespace Carbon.Graphics.Windowing.Tests;

public sealed class DisplayModeRulesTests
{
    [Theory]
    [InlineData(WindowDisplayMode.Windowed, WindowDisplayMode.Borderless, WindowDisplayMode.Borderless)]
    [InlineData(WindowDisplayMode.Windowed, WindowDisplayMode.Fullscreen, WindowDisplayMode.Fullscreen)]
    [InlineData(WindowDisplayMode.Borderless, WindowDisplayMode.Borderless, WindowDisplayMode.Windowed)]
    [InlineData(WindowDisplayMode.Fullscreen, WindowDisplayMode.Fullscreen, WindowDisplayMode.Windowed)]
    public void Toggle_SwitchesBetweenWindowedAndTheLastFullMode(
        WindowDisplayMode current, WindowDisplayMode lastFull, WindowDisplayMode expected) =>
        DisplayModeRules.Toggle(current, lastFull).Should().Be(expected);

    [Theory]
    [InlineData(true, 60, 0.0)]
    [InlineData(false, 60, 60.0)]
    [InlineData(false, 144, 144.0)]
    [InlineData(false, 0, 0.0)]
    public void FrameRateLimit_CountsTheCapOnlyWithVSyncOff(bool vsync, int cap, double expected) =>
        DisplayModeRules.FrameRateLimit(vsync, cap).Should().Be(expected);
}

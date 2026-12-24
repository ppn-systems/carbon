// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Window;
using FluentAssertions;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using Xunit;

namespace Carbon.Graphics.Windowing.Tests;

public sealed class DisplayModeRulesTests
{
    private static readonly Vector2D<int> s_origin = new(1920, 0);
    private static readonly Vector2D<int> s_monitor = new(2560, 1440);
    private static readonly Vector2D<int> s_windowed = new(1280, 720);

    [Theory]
    [InlineData(1280, 720, 1920, 1080, 1280, 720)]
    [InlineData(4000, 3000, 1920, 1080, 1920, 1080)]
    [InlineData(100, 100, 1920, 1080, 960, 540)]
    [InlineData(1280, 720, 800, 480, 960, 540)]
    public void ClampWindowSize_FitsTheMonitorAndKeepsTheMinimum(
        int width, int height, int monitorWidth, int monitorHeight, int expectedWidth, int expectedHeight) =>
        DisplayModeRules.ClampWindowSize(width, height, new Vector2D<int>(monitorWidth, monitorHeight))
            .Should().Be((expectedWidth, expectedHeight));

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

    [Fact]
    public void Plan_Borderless_CoversTheWholeMonitorWithoutABorder() =>
        DisplayModeRules.Plan(WindowDisplayMode.Borderless, s_origin, s_monitor, s_windowed, resizable: true)
            .Should().Be(new DisplayModePlan(WindowState.Normal, WindowBorder.Hidden, s_origin, s_monitor));

    [Fact]
    public void Plan_Fullscreen_TakesTheMonitor() =>
        DisplayModeRules.Plan(WindowDisplayMode.Fullscreen, s_origin, s_monitor, s_windowed, resizable: true)
            .State.Should().Be(WindowState.Fullscreen);

    [Fact]
    public void Plan_Windowed_CentresTheWindowedSizeOnTheMonitor() =>
        DisplayModeRules.Plan(WindowDisplayMode.Windowed, s_origin, s_monitor, s_windowed, resizable: true)
            .Should().Be(new DisplayModePlan(WindowState.Normal, WindowBorder.Resizable, new Vector2D<int>(2560, 360), s_windowed));

    [Fact]
    public void Plan_WindowedAsHighAsTheMonitor_KeepsRoomForTheTitleBar() =>
        DisplayModeRules.Plan(WindowDisplayMode.Windowed, s_origin, s_monitor, s_monitor, resizable: true)
            .Should().Be(new DisplayModePlan(
                WindowState.Normal, WindowBorder.Resizable, new Vector2D<int>(1920, 32), new Vector2D<int>(2560, 1408)));

    [Theory]
    [InlineData(100, 100, true)]
    [InlineData(2500, 100, false)] // on a monitor to the right that is gone
    [InlineData(100, 0, false)] // the title bar is above the screen
    [InlineData(100, 1200, false)]
    public void IsTitleBarOnScreen_NeedsTheTitleBarOnAMonitor(int x, int y, bool expected) =>
        DisplayModeRules.IsTitleBarOnScreen(
                new Vector2D<int>(x, y), 1280, [new Rectangle<int>(0, 0, 1920, 1080)])
            .Should().Be(expected);
}

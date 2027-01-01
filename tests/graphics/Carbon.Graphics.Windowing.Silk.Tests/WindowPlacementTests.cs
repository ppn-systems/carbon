// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Graphics.Windowing.Configuration;
using Carbon.Graphics.Windowing.Silk.Window;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Maths;
using Silk.NET.Windowing;
using Xunit;

namespace Carbon.Graphics.Windowing.Silk.Tests;

/// <summary>The display mode over switches of a window on a fake desktop of one or two 1920×1080 monitors.</summary>
public sealed class WindowPlacementTests
{
    private static readonly Rectangle<int> s_left = new(0, 0, 1920, 1080);
    private static readonly Rectangle<int> s_right = new(1920, 0, 1920, 1080);

    private readonly IWindow _window = Substitute.For<IWindow>();
    private readonly List<Rectangle<int>> _monitors = [s_left];

    public WindowPlacementTests()
    {
        IMonitor monitor = Substitute.For<IMonitor>();
        monitor.Bounds.Returns(s_left);
        monitor.VideoMode.Returns(new VideoMode(new Vector2D<int>(1920, 1080)));
        _window.Monitor.Returns(monitor);
        _window.IsInitialized.Returns(true);
        _window.WindowState = WindowState.Normal;
        _window.Position = new Vector2D<int>(100, 200);
        _window.Size = new Vector2D<int>(1280, 720);
    }

    [Fact]
    public void TrySwitch_ToAFullModeAndBack_RestoresSizeAndPlace()
    {
        WindowPlacement placement = this.Placement();

        placement.TrySwitch(WindowDisplayMode.Borderless).Should().BeTrue();
        this.Window(WindowState.Normal, WindowBorder.Hidden, 0, 0, 1920, 1080);

        placement.TrySwitch(WindowDisplayMode.Windowed).Should().BeTrue();
        this.Window(WindowState.Normal, WindowBorder.Resizable, 100, 200, 1280, 720);
        placement.LastFullMode.Should().Be(WindowDisplayMode.Borderless);

        placement.TrySwitch(WindowDisplayMode.Fullscreen).Should().BeTrue();
        _window.WindowState.Should().Be(WindowState.Fullscreen);
        _window.WindowBorder.Should().Be(WindowBorder.Hidden);
        placement.LastFullMode.Should().Be(WindowDisplayMode.Fullscreen);

        placement.TrySwitch(WindowDisplayMode.Windowed).Should().BeTrue();
        this.Window(WindowState.Normal, WindowBorder.Resizable, 100, 200, 1280, 720);
    }

    [Fact]
    public void TrySwitch_ToTheCurrentMode_ChangesNothing()
    {
        WindowPlacement placement = this.Placement();

        placement.TrySwitch(WindowDisplayMode.Windowed).Should().BeFalse();

        this.Window(WindowState.Normal, default, 100, 200, 1280, 720);
    }

    [Fact]
    public void Resized_InAWindow_IsRemembered_InAFullModeIsNot()
    {
        WindowPlacement placement = this.Placement();
        placement.Resized(new Vector2D<int>(1400, 800));

        placement.TrySwitch(WindowDisplayMode.Borderless);
        placement.Resized(new Vector2D<int>(1920, 1080));
        placement.TrySwitch(WindowDisplayMode.Windowed);

        placement.WindowedSize.Should().Be((1400, 800));
        _window.Size.Should().Be(new Vector2D<int>(1400, 800));
    }

    [Fact]
    public void Resized_ByTheSwitchItself_IsNotRemembered()
    {
        WindowPlacement placement = this.Placement(height: 1080);
        _window.When(w => w.Size = Arg.Any<Vector2D<int>>()).Do(call => placement.Resized(call.Arg<Vector2D<int>>()));

        placement.TrySwitch(WindowDisplayMode.Borderless);
        placement.TrySwitch(WindowDisplayMode.Windowed);

        _window.Size.Y.Should().Be(1080 - MonitorRules.TitleBarHeight, "the title bar needs room on this monitor");
        placement.WindowedSize.Should().Be((1280, 1080));
    }

    [Fact]
    public void TrySwitch_FromAMaximisedWindow_KeepsThePlaceRememberedBefore()
    {
        WindowPlacement placement = this.Placement();
        placement.TrySwitch(WindowDisplayMode.Borderless);
        placement.TrySwitch(WindowDisplayMode.Windowed);
        _window.WindowState = WindowState.Maximized;
        _window.Position = new Vector2D<int>(0, 30);

        placement.TrySwitch(WindowDisplayMode.Borderless);
        placement.TrySwitch(WindowDisplayMode.Windowed);

        this.Window(WindowState.Normal, WindowBorder.Resizable, 100, 200, 1280, 720);
    }

    [Theory]
    [InlineData(false, 2200, 300)]
    [InlineData(true, 320, 180)]
    public void TrySwitch_BackToAWindow_CentresItWhenItsMonitorIsGone(bool gone, int x, int y)
    {
        _monitors.Add(s_right);
        WindowPlacement placement = this.Placement();
        _window.Position = new Vector2D<int>(2200, 300);
        placement.TrySwitch(WindowDisplayMode.Borderless);
        if (gone)
        {
            _monitors.Remove(s_right);
        }

        placement.TrySwitch(WindowDisplayMode.Windowed);

        this.Window(WindowState.Normal, WindowBorder.Resizable, x, y, 1280, 720);
    }

    [Fact]
    public void Show_FitsTheSizeToTheMonitorAndTakesTheConfiguredMode()
    {
        WindowPlacement placement = this.Placement(3000, 2000, WindowDisplayMode.Borderless, clamp: true);

        placement.Show();

        _window.IsVisible.Should().BeTrue();
        placement.WindowedSize.Should().Be((1920, 1080));
        this.Window(WindowState.Normal, WindowBorder.Hidden, 0, 0, 1920, 1080);
    }

    [Fact]
    public void TrySwitch_BeforeTheNativeWindow_ChangesTheModeOnly()
    {
        _window.IsInitialized.Returns(false);
        WindowPlacement placement = this.Placement();

        placement.TrySwitch(WindowDisplayMode.Fullscreen).Should().BeTrue();

        placement.DisplayMode.Should().Be(WindowDisplayMode.Fullscreen);
        this.Window(WindowState.Normal, default, 100, 200, 1280, 720);
    }

    private WindowPlacement Placement(int width = 1280, int height = 720, WindowDisplayMode mode = WindowDisplayMode.Windowed, bool clamp = false) =>
        new(_window, () => _monitors, new WindowSettings { Width = width, Height = height, DisplayMode = mode, ClampSizeToMonitor = clamp });

    private void Window(WindowState state, WindowBorder border, int x, int y, int width, int height)
    {
        _window.WindowState.Should().Be(state);
        _window.WindowBorder.Should().Be(border);
        _window.Position.Should().Be(new Vector2D<int>(x, y));
        _window.Size.Should().Be(new Vector2D<int>(width, height));
    }
}

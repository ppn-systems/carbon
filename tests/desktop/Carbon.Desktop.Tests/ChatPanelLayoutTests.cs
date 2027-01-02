// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Carbon.App.Abstractions.Chat;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Hud.Chat;
using Carbon.App.Hud.Common.Frames;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The chat panel sits bottom-left and never covers the hotbar, vitals, skill bar or oxygen bar (ADR-058).</summary>
public sealed class ChatPanelLayoutTests
{
    public static TheoryData<int, int> CommonWindows => new()
    {
        { 800, 600 },
        { 1024, 768 },
        { 1280, 720 },
        { 1280, 1024 },
        { 1366, 768 },
        { 1440, 900 },
        { 1600, 900 },
        { 1920, 1080 },
        { 2560, 1080 },
        { 2560, 1440 },
        { 3840, 2160 },
    };

    [Theory]
    [MemberData(nameof(CommonWindows))]
    public void GetPanelRect_CommonResolutions_NeverOverlapsTheBottomCluster(int windowWidth, int windowHeight)
    {
        (int w, int h) = Canvas(windowWidth, windowHeight);
        RectangleF panel = ChatPanelLayout.GetPanelRect(w, h);

        float startX = BottomBarLayout.GetVitalsStartX(w);
        RectangleF hotbarFrame = new(startX - 7f, h - 54f - 16f - 7f, BottomBarLayout.VitalsClusterWidth + 14f, 54f + 14f);
        RectangleF vitals = new(startX, BottomBarLayout.GetVitalsTop(h), BottomBarLayout.VitalsClusterWidth, h - BottomBarLayout.GetVitalsTop(h));
        RectangleF skillBar = BottomBarLayout.GetSkillBarFrameRect(w, h);
        RectangleF oxygen = BottomBarLayout.GetOxygenBarRect(w, h);

        panel.Width.Should().BeGreaterThanOrEqualTo(ChatPanelLayout.MinWidth - 20f, "the panel stays readable");
        panel.Height.Should().BeGreaterThan(100f);
        panel.X.Should().BeGreaterThanOrEqualTo(0f);
        panel.Y.Should().BeGreaterThanOrEqualTo(0f);
        panel.Right.Should().BeLessThanOrEqualTo(w);
        panel.Bottom.Should().BeLessThanOrEqualTo(h);
        foreach ((string name, RectangleF rect) in new[] { ("hotbar", hotbarFrame), ("vitals", vitals), ("skill bar", skillBar), ("oxygen bar", oxygen) })
        {
            panel.Intersects(rect).Should().BeFalse($"the chat panel must not cover the {name} at {windowWidth}x{windowHeight} (canvas {w}x{h})");
        }
    }

    [Theory]
    [MemberData(nameof(CommonWindows))]
    public void GetPanelRect_CommonResolutions_StaysClearOfTheMinimapColumn(int windowWidth, int windowHeight)
    {
        (int w, int h) = Canvas(windowWidth, windowHeight);
        RectangleF panel = ChatPanelLayout.GetPanelRect(w, h);

        panel.Intersects(RightColumnLayout.GetMinimapFrameRect(w)).Should().BeFalse();
        panel.Intersects(RightColumnLayout.GetClockRect(w, showMinimap: true)).Should().BeFalse();
    }

    [Fact]
    public void GetPanelRect_WideCanvas_SitsAtTheBottomLeftCorner()
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(1280, 720);

        panel.X.Should().Be(RightColumnLayout.EdgeMargin);
        panel.Bottom.Should().Be(720 - RightColumnLayout.EdgeMargin);
        panel.Width.Should().BeLessThanOrEqualTo(ChatPanelLayout.MaxWidth);
    }

    [Fact]
    public void TabsLogAndInput_StayInsideThePanel_WithoutOverlappingEachOther()
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(1280, 720);
        RectangleF log = ChatPanelLayout.GetLogRect(in panel);
        RectangleF input = ChatPanelLayout.GetInputRect(in panel);
        List<RectangleF> tabs = [.. Enumerable.Range(0, ChatTabs.Count).Select(t => ChatPanelLayout.GetTabRect(in panel, (ChatTab)t))];

        foreach (RectangleF r in tabs.Append(log).Append(input))
        {
            r.X.Should().BeGreaterThanOrEqualTo(panel.X);
            r.Right.Should().BeLessThanOrEqualTo(panel.Right);
            r.Y.Should().BeGreaterThanOrEqualTo(panel.Y);
            r.Bottom.Should().BeLessThanOrEqualTo(panel.Bottom);
        }

        tabs.Should().OnlyContain(t => !t.Intersects(log) && !t.Intersects(input));
        log.Intersects(input).Should().BeFalse();
        for (int i = 1; i < tabs.Count; i++)
        {
            tabs[i - 1].Intersects(tabs[i]).Should().BeFalse();
        }
    }

    [Theory]
    [InlineData(0f, 90f)]
    [InlineData(14f, 90f)]
    [InlineData(70f, 138f)]
    [InlineData(1000f, 220f)]
    public void GetBoxRect_IsAsTallAsItsLines_WithTheFootStill(float linesHeight, float expected)
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(1280, 720);

        RectangleF box = ChatPanelLayout.GetBoxRect(in panel, linesHeight);

        box.Height.Should().Be(expected);
        box.Bottom.Should().Be(panel.Bottom);
        ChatPanelLayout.GetLogRect(in box).Bottom.Should().Be(ChatPanelLayout.GetLinesBottom(in panel), "a line stays put when the box comes");
    }

    [Fact]
    public void GetQuietRect_ReachesUpToTheHighestShownLine_AndNoFurther()
    {
        RectangleF panel = ChatPanelLayout.GetPanelRect(1280, 720);

        ChatPanelLayout.GetQuietRect(in panel, 0f).Height.Should().Be(ChatPanelLayout.HoverStripHeight);
        ChatPanelLayout.GetQuietRect(in panel, 80f).Y.Should().Be(ChatPanelLayout.GetLinesBottom(in panel) - 80f);
    }

    private static (int Width, int Height) Canvas(int windowWidth, int windowHeight)
    {
        float scale = UiScale.Fit(windowWidth, windowHeight);
        return ((int)MathF.Floor(windowWidth / scale), (int)MathF.Floor(windowHeight / scale));
    }
}

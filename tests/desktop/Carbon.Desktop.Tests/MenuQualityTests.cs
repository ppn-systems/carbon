// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Reflection;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Skin;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The menus are drawn in the quality in use: forced, chosen, or judged by the graphics chip (ADR-041).</summary>
public sealed class MenuQualityTests
{
    private const string Software = "llvmpipe (LLVM 17.0.6, 256 bits)";
    private const string Integrated = "Intel(R) UHD Graphics 620";
    private const string Dedicated = "NVIDIA GeForce RTX 3070/PCIe/SSE2";

    [Theory]
    [InlineData(Software, null, null, true)]
    [InlineData(Integrated, null, null, false)]
    [InlineData(Dedicated, null, null, false)]
    [InlineData(Dedicated, GraphicsQuality.Low, null, true)]
    [InlineData(Software, GraphicsQuality.High, null, false)]
    [InlineData(Dedicated, GraphicsQuality.High, "low", true)]
    [InlineData(Software, GraphicsQuality.Low, "high", false)]
    public void A_menu_on_auto_is_drawn_as_the_machine_is_judged(string chip, GraphicsQuality? saved, string? forced, bool low)
    {
        using MenuRecordStage stage = new(1280, 720, servers: 1, worlds: 1, forcedQuality: forced, motion: true);
        stage.Flow.Files.Settings.Settings.Display.GraphicsQuality = saved;
        stage.Flow.Stage.GraphicsChip = chip;

        MenuScene scene = stage.Open("servers");
        stage.Flow.Backdrop.Advance(0.1f, pointer: 1f);

        PropertyInfo skin = typeof(MenuScene).GetProperty("Skin", BindingFlags.Instance | BindingFlags.NonPublic)!;
        ((NineSliceUiSkin)skin.GetValue(scene)!).Requests.SoftShadows.Should().Be(!low);
        (stage.Flow.Backdrop.Clock.Pointer == 0f).Should().Be(low, "a low backdrop does not follow the pointer");
    }
}

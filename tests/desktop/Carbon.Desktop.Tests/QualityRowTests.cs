// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The graphics quality a new player has, and the row that changes it (ADR-041).</summary>
public sealed class QualityRowTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"carbon-quality-{Guid.NewGuid():N}.ini");

    [Theory]
    [InlineData("llvmpipe (LLVM 17.0.6, 256 bits)", GraphicsQuality.Low)]
    [InlineData("Intel(R) UHD Graphics 620", GraphicsQuality.Medium)]
    [InlineData("NVIDIA GeForce RTX 3070/PCIe/SSE2", GraphicsQuality.High)]
    public void A_new_player_gets_the_quality_of_the_chip(string renderer, GraphicsQuality expected)
    {
        GraphicsQuality? saved = new UiSettingsStore(_path).Settings.Display.GraphicsQuality;

        GraphicsQualityPolicy.Resolve(null, saved, renderer).Should().Be(expected);
    }

    [Fact]
    public void The_row_goes_auto_low_medium_high_and_the_file_follows()
    {
        UiSettingsStore store = new(_path);
        SettingsModalWidget modal = new(store);
        modal.SelectTab(SettingsPage.Options);

        foreach (GraphicsQuality? next in new GraphicsQuality?[] { GraphicsQuality.Low, GraphicsQuality.Medium, GraphicsQuality.High, null })
        {
            Press(modal).Should().Be(SettingsModalAction.SettingChanged);

            store.Settings.Display.GraphicsQuality.Should().Be(next);
            SettingsFiles.Load(_path).Display.GraphicsQuality.Should().Be(next);
        }
    }

    [Fact]
    public void A_quality_left_over_from_the_old_start_is_auto()
    {
        File.WriteAllText(_path, "display.graphics_quality = high\n");
        using StringWriter said = new();
        UiSettingsStore store = new(_path, said);

        store.Settings.Display.GraphicsQuality.Should().BeNull("the line of the old start says nothing about what was chosen");
        said.ToString().Should().Contain(".ini:1:", "it is reported by its number");

        store.Save(store.Settings.Display);

        File.ReadAllText(_path).Should().Contain("display.quality = auto").And.NotContain("graphics_quality");
        File.ReadAllText(_path + ".bak").Should().Contain("display.graphics_quality = high");
    }

    public void Dispose()
    {
        File.Delete(_path);
        File.Delete(_path + ".bak");
    }

    private static SettingsModalAction Press(SettingsModalWidget modal)
    {
        (float x, float y) = (SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Ox, SettingsModalLayout.Frame(SettingsPage.Options, 1280, 720).Oy);
        RectangleF row = SettingsModalLayout.GetDisplayOptionRect(x, y, (int)DisplayRow.GraphicsQuality);
        return modal.HandleClick(new Vector2(row.X + (row.Width / 2f), row.Y + (row.Height / 2f)), 1280, 720, default);
    }
}

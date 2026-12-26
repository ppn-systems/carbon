// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using Carbon.Configuration.Modding;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Scenes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A pack the player chose is on, whatever its manifest says of it.</summary>
[Collection("GameText")]
public sealed class ModPackChosenTests : IDisposable
{
    public void Dispose() => _ = GameText.Initialize("en");

    [Fact]
    public void A_pack_off_by_its_manifest_loads_once_chosen()
    {
        _ = GameText.Initialize("en");
        using MenuRecordStage stage = new(1280, 720, 1, 1);
        stage.Pack("asleep", enabled: false);
        MenuScene screen = stage.Screen("mods");
        stage.Standing(screen).Should().Contain("available=[asleep]");

        stage.Send(screen, "Tab");
        stage.Send(screen, "Space");
        stage.Send(screen, "Esc");

        stage.Standing(screen).Should().Contain("\"loadOrder\":[\"asleep\"]");
        stage.Standing(stage.Screen("mods")).Should().Contain("chosen=[asleep,");
        ModDiscovery.Discover(stage.ModsDirectory).Select(pack => pack.Manifest.Id).Should().Equal("asleep");
    }
}

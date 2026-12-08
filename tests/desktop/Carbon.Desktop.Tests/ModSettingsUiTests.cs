// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Settings;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class ModSettingsUiTests
{
    private static Vector2 CenterOf(in RectangleF r) => new(r.X + (r.Width * 0.5f), r.Y + (r.Height * 0.5f));

    [Fact]
    public void SettingsModState_ShouldToggleReorderAndBuildEngineLoadOrderDocument()
    {
        SettingsModState state = new();
        state.SetForTesting(
            "mods",
            [new ServerModSummary("crimson_relics", "Crimson Relics", "1.0.0")],
            [
                new LocalModListItem("top_pack", "Top Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
                new LocalModListItem("base_pack", "Base Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
                new LocalModListItem("disabled_pack", "Disabled Pack", "1.0.0", isEnabled: false, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
            ],
            isConnected: true);

        // Initial top-is-highest UI order ("top_pack", "base_pack") maps to engine order ("base_pack", "top_pack").
        Carbon.Configuration.Modding.ModToggleDocument initialDoc = state.BuildToggleDocument();
        initialDoc.LoadOrder.Should().Equal("base_pack", "top_pack");
        initialDoc.DisabledMods.Should().Equal("disabled_pack");

        // Move "base_pack" up so it overrides "top_pack".
        state.MovePriorityUp(1).Should().BeTrue();
        state.IsDirty.Should().BeTrue();
        state.LocalMods[0].Id.Should().Be("base_pack");
        state.LocalMods[1].Id.Should().Be("top_pack");

        // Enable "disabled_pack" via ToggleLocal.
        state.ToggleLocal(2).Should().BeTrue();
        state.LocalMods.Should().OnlyContain(m => m.IsEnabled);

        Carbon.Configuration.Modding.ModToggleDocument editedDoc = state.BuildToggleDocument();
        editedDoc.DisabledMods.Should().BeEmpty();
        editedDoc.LoadOrder.Should().Equal("disabled_pack", "top_pack", "base_pack");
    }

    [Fact]
    public void SettingsModalWidget_ModsButtonAndDone_ShouldNavigateAndEmitModsChanged()
    {
        UiSettings settings = new();
        SettingsModalWidget modal = new();
        modal.ModState.SetForTesting(
            "mods",
            [new ServerModSummary("crimson_relics", "Crimson Relics", "1.0.0")],
            [
                new LocalModListItem("my_pack", "My Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
            ],
            isConnected: true);

        // Click Mods... in Pause Menu -> navigates to SettingsPage.Mods.
        modal.HandleClick(CenterOf(SettingsModalWidget.GetMenuModsRectForTesting(1280, 720)), settings, 1280, 720)
            .Should().Be(SettingsModalAction.SettingChanged);
        modal.CurrentPage.Should().Be(SettingsPage.Mods);

        // Toggle local mod row 0 via UI button.
        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720);
        modal.HandleClick(CenterOf(SettingsModsPage.GetLocalToggleRect(ox, oy, 0)), settings, 1280, 720)
            .Should().Be(SettingsModalAction.SettingChanged);
        modal.ModState.IsDirty.Should().BeTrue();
        modal.ModState.LocalMods[0].IsEnabled.Should().BeFalse();

        // Done with dirty mod changes returns ModsChanged and clears dirty flag.
        modal.HandleClick(CenterOf(SettingsModalWidget.GetModsDoneButtonRectForTesting(1280, 720)), settings, 1280, 720)
            .Should().Be(SettingsModalAction.ModsChanged);
        modal.CurrentPage.Should().Be(SettingsPage.Menu);
        modal.ModState.IsDirty.Should().BeFalse();
    }
}

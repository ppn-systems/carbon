// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Configuration.Modding;
using Carbon.Configuration.Modding.Assets;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Banners;
using Carbon.Desktop.Hud.Settings;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Scenes;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Scenes.Abstractions;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Scenes.Transitions;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Graphics.Windowing.Input;
using FluentAssertions;
using NSubstitute;
using Silk.NET.Input;
using Xunit;
using Carbon.Desktop.Tests.Fakes;

namespace Carbon.Desktop.Tests;

[Collection("GameText")]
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
                new LocalModListItem("top_pack", "Top Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false, description: "Overrides textures"),
                new LocalModListItem("base_pack", "Base Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
                new LocalModListItem("disabled_pack", "Disabled Pack", "1.0.0", isEnabled: false, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
            ],
            isConnected: true);

        // Initial top-is-highest UI order ("top_pack", "base_pack") maps to engine order ("base_pack", "top_pack").
        ModToggleDocument initialDoc = state.BuildToggleDocument();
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
        state.EnabledLocalCount.Should().Be(3);

        ModToggleDocument editedDoc = state.BuildToggleDocument();
        editedDoc.DisabledMods.Should().BeEmpty();
        editedDoc.LoadOrder.Should().Equal("disabled_pack", "top_pack", "base_pack");

        // ID-based move & disable keep state normalized.
        state.MovePriorityDownById("base_pack").Should().BeTrue();
        state.LocalMods[0].Id.Should().Be("top_pack");
        state.DisableLocalById("disabled_pack").Should().BeTrue();
        state.EnabledLocalCount.Should().Be(2);
    }

    [Fact]
    public void SettingsModalWidget_TwoColumnModsPage_ShouldMoveBetweenAvailableAndSelectedAndIgnoreLockedRows()
    {
        SettingsModalWidget modal = new(new UiSettingsStore());
        modal.Mods.State.SetForTesting(
            "mods",
            [new ServerModSummary("crimson_relics", "Crimson Relics", "1.0.0")],
            [
                new LocalModListItem("top_pack", "Top Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
                new LocalModListItem("base_pack", "Base Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: false, hasConfig: true, hasScripts: false),
            ],
            isConnected: true);

        // Click Mods... in Pause Menu -> navigates to SettingsPage.Mods.
        modal.HandleClick(CenterOf(SettingsRects.MenuMods(1280, 720)), 1280, 720, default)
            .Should().Be(SettingsModalAction.SettingChanged);
        modal.CurrentPage.Should().Be(SettingsPage.Mods);

        (float ox, float oy, _, _) = SettingsModalLayout.Frame(SettingsPage.Mods, 1280, 720);

        // Click upper-right quadrant (▲) on Selected slot 1 ("base_pack") -> moves above "top_pack".
        RectangleF selSlot1Emblem = SettingsModsPage.GetSelectedEmblemRect(ox, oy, 1);
        Vector2 moveUpPos = new(selSlot1Emblem.X + (selSlot1Emblem.Width * 0.75f), selSlot1Emblem.Y + (selSlot1Emblem.Height * 0.25f));
        modal.HandleClick(moveUpPos, 1280, 720, default).Should().Be(SettingsModalAction.SettingChanged);
        modal.Mods.State.LocalMods[0].Id.Should().Be("base_pack");

        // Click left half (◀) on Selected slot 0 ("base_pack") -> moves to Available column.
        RectangleF selSlot0Emblem = SettingsModsPage.GetSelectedEmblemRect(ox, oy, 0);
        Vector2 moveLeftPos = new(selSlot0Emblem.X + (selSlot0Emblem.Width * 0.25f), selSlot0Emblem.Y + (selSlot0Emblem.Height * 0.5f));
        modal.HandleClick(moveLeftPos, 1280, 720, default).Should().Be(SettingsModalAction.SettingChanged);
        modal.Mods.State.EnabledLocalCount.Should().Be(1);
        modal.Mods.State.LocalMods[1].Id.Should().Be("base_pack");
        modal.Mods.State.LocalMods[1].IsEnabled.Should().BeFalse();

        // Clicking locked Server Synced (slot 1 now) or Carbon Default (slot 2) does nothing.
        RectangleF lockedServerEmblem = SettingsModsPage.GetSelectedEmblemRect(ox, oy, 1);
        modal.HandleClick(new Vector2(lockedServerEmblem.X + 4f, lockedServerEmblem.Y + 4f), 1280, 720, default)
            .Should().Be(SettingsModalAction.None);

        // Click Available slot 0 ("base_pack") -> moves back to Selected.
        modal.HandleClick(CenterOf(SettingsModsPage.GetAvailableEmblemRect(ox, oy, 0)), 1280, 720, default)
            .Should().Be(SettingsModalAction.SettingChanged);
        modal.Mods.State.EnabledLocalCount.Should().Be(2);

        // Done goes back to the menu; the choices stay dirty for whoever writes them on leaving the page.
        modal.HandleClick(CenterOf(SettingsRects.Done(1280, 720, SettingsPage.Mods)), 1280, 720, default)
            .Should().Be(SettingsModalAction.SettingChanged);
        modal.CurrentPage.Should().Be(SettingsPage.Menu);
        modal.Mods.State.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task ModsScene_ShouldSplitAvailableSelectedAndPersistOnDone()
    {
        string tempMods = Path.Combine(Path.GetTempPath(), $"carbon_mods_ui_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempMods);
        try
        {
            string alphaDir = Path.Combine(tempMods, "alpha_pack");
            Directory.CreateDirectory(Path.Combine(alphaDir, "assets", "art"));
            await File.WriteAllTextAsync(
                Path.Combine(alphaDir, "mod.json"),
                """{"id":"alpha_pack","name":"Alpha Pack","version":"1.2.0","description":"High-res sprites","enabled":true}""");

            string betaDir = Path.Combine(tempMods, "beta_pack");
            Directory.CreateDirectory(betaDir);
            await File.WriteAllTextAsync(
                Path.Combine(betaDir, "mod.json"),
                """{"id":"beta_pack","name":"Beta Pack","version":"0.9.0","description":"Optional muted pack","enabled":true}""");

            ModToggleStore.Save(tempMods, new ModToggleDocument
            {
                DisabledMods = ["beta_pack"],
                LoadOrder = ["alpha_pack"],
            });

            IWorldSession session = QuietWorld.For<IWorldSession>();
            session.IsConnected.Returns(false);
            IInputState input = Substitute.For<IInputState>();
            input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
            MouseSnapshot mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
            input.Mouse.Returns(_ => mouse);

            IGameWindow window = Substitute.For<IGameWindow>();
            window.Width.Returns(1280);
            window.Height.Returns(720);
            window.Input.Returns(input);

            List<IScene> transitions = [];
            ISceneDirector director = Substitute.For<ISceneDirector>();
            director.When(d => d.ChangeScene(Arg.Any<IScene>(), Arg.Any<SceneTransitionPayload?>(), Arg.Any<float>()))
                .Do(call => transitions.Add(call.Arg<IScene>()));

            SceneContext context = new(window, new Camera2D(1280f, 720f), director);
            DesktopOptions options = new() { ModsDirectory = tempMods };
            using MenuFlow flow = new MenuFlowBuilder
            {
                Session = session,
                Options = options,
                Camera = new Camera2D(1280f, 720f),
                Accounts = Substitute.For<IRememberedAccountStore>(),
                Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
                Probe = new DummyProbe(),
            }.Build();

            bool backCalled = false;
            using ModsScene scene = new(
                flow,
                () =>
                {
                    backCalled = true;
                    return new StartScene(flow);
                });

            try
            {
                scene.Enter(context);
                scene.Update(context, 0.016);

                scene.Page.Board.Packs.Available.Count.Should().Be(1); // beta_pack
                scene.Page.Board.Packs.Chosen.Count.Should().Be(2);  // alpha_pack + Carbon Default
                scene.PanelBounds.Bottom.Should().BeLessThanOrEqualTo(684f);

                // Click Available slot 0 emblem -> enables beta_pack.
                bool[] down = new bool[8];
                down[(int)MouseButton.Left] = true;
                Vector2 availCenter = CenterOf(scene.Page.Board.AvailableEmblemRect(0));
                mouse = new MouseSnapshot(availCenter, availCenter, Vector2.Zero, down, new bool[8]);
                scene.Update(context, 0.016);

                mouse = new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], down);
                scene.Update(context, 0.016);

                scene.Page.Board.Packs.Available.Count.Should().Be(0);
                scene.Page.Board.Packs.Chosen.Count.Should().Be(3); // alpha_pack, beta_pack, Carbon Default

                // Click Done -> persists updated mods.json and invokes back callback.
                Vector2 doneCenter = CenterOf(scene.Page.DoneButtonBounds);
                mouse = new MouseSnapshot(doneCenter, doneCenter, Vector2.Zero, down, new bool[8]);
                scene.Update(context, 0.016);

                backCalled.Should().BeTrue();
                ModToggleDocument saved = ModToggleStore.Read(tempMods);
                saved.DisabledMods.Should().BeEmpty();
                saved.LoadOrder.Should().Equal("beta_pack", "alpha_pack");
            }
            finally
            {
                foreach (IScene s in transitions)
                {
                    s.Dispose();
                }

                director.Dispose();
                window.Dispose();
                await session.DisposeAsync();
            }
        }
        finally
        {
            if (Directory.Exists(tempMods))
            {
                Directory.Delete(tempMods, recursive: true);
            }
        }
    }

    [Fact]
    public void SettingsModState_ShouldFlagApiMismatchAndMissingDependenciesUntilSatisfied()
    {
        SettingsModState state = new();
        state.SetForTesting(
            "mods",
            [new ServerModSummary("server_core", "Server Core", "1.0.0")],
            [
                new LocalModListItem(
                    "addon_pack",
                    "Addon Pack",
                    "1.0.0",
                    isEnabled: true,
                    manifestEnabled: true,
                    hasAssets: true,
                    hasConfig: false,
                    hasScripts: false,
                    carbonApiVersion: "2.0",
                    dependencies: ["base_lib", "server_core"]),
                new LocalModListItem(
                    "base_lib",
                    "Base Lib",
                    "1.0.0",
                    isEnabled: false,
                    manifestEnabled: true,
                    hasAssets: false,
                    hasConfig: true,
                    hasScripts: false,
                    carbonApiVersion: "1.0"),
            ],
            isConnected: true);

        LocalModListItem addon = state.LocalMods[0];
        addon.IsApiCompatible.Should().BeFalse();
        addon.MissingDependencies.Should().Equal("base_lib");

        // Enabling base_lib clears missing dependency warning while keeping incompatible API warning.
        state.EnableLocalById("base_lib").Should().BeTrue();
        addon.MissingDependencies.Should().BeEmpty();
        addon.IsApiCompatible.Should().BeFalse();
    }

    [Fact]
    public void ModRowTexts_AfterAMissingDependencyIsEnabled_DropTheWarning()
    {
        SettingsModState state = new();
        state.SetForTesting(
            "mods",
            [],
            [
                new LocalModListItem("addon", "Addon", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false, description: "Adds", dependencies: ["lib"]),
                new LocalModListItem("lib", "Lib", "1.0.0", isEnabled: false, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false),
            ],
            isConnected: false);
        LocalModListItem addon = state.LocalMods[0];
        ModPackList packs = new(state);
        Row(packs, addon.Id).IsWarning.Should().BeTrue();

        state.EnableLocalById("lib").Should().BeTrue();

        Row(packs, addon.Id).Should().Match<ModPackRow>(row => row.Description == "Adds" && !row.IsWarning && row.WarnBadge == null);
    }

    [Fact]
    public async Task ModsScene_AnswersTheKeyboardLikeTheOtherLists()
    {
        string mods = Path.Combine(Path.GetTempPath(), $"carbon-mods-keys-{Guid.NewGuid():N}");
        foreach (string id in (string[])["aaa", "bbb"])
        {
            _ = Directory.CreateDirectory(Path.Combine(mods, id));
            await File.WriteAllTextAsync(
                Path.Combine(mods, id, "mod.json"), $$"""{"id":"{{id}}","name":"{{id}}","version":"1.0.0","enabled":false}""").ConfigureAwait(true);
        }

        _ = GameText.Initialize("en");
        IWorldSession session = QuietWorld.For<IWorldSession>();
        IInputState input = Substitute.For<IInputState>();
        KeyboardSnapshot keyboard = new(new bool[512], new bool[512]);
        input.Keyboard.Returns(_ => keyboard);
        MouseSnapshot mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
        input.Mouse.Returns(_ => mouse);
        using IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        using ISceneDirector director = Substitute.For<ISceneDirector>();
        SceneContext context = new(window, new Camera2D(1280f, 720f), director);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = session,
            Options = new DesktopOptions { ModsDirectory = mods },
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
            Probe = new DummyProbe(),
        }.Build();
        bool left = false;
        using ModsScene scene = new(flow, () =>
        {
            left = true;
            return new StartScene(flow);
        });
        scene.Enter(context);
        scene.Update(context, 0.016);

        void Press(Key key, bool shift = false)
        {
            bool[] down = new bool[512];
            down[(int)key] = true;
            down[(int)Key.ShiftLeft] = shift;
            keyboard = new KeyboardSnapshot(down, new bool[512]);
            scene.Update(context, 0.016);
            keyboard = new KeyboardSnapshot(new bool[512], new bool[512]);
        }

        try
        {
            // The search box keeps its keys: nothing is chosen from it.
            Press(Key.Down);
            Press(Key.Enter);
            scene.Page.Board.Packs.Available.Count.Should().Be(2);
            scene.Page.Board.Cursor.Column.Should().Be(ModPackColumn.None);

            Press(Key.Tab);
            scene.Page.Board.Cursor.Column.Should().Be(ModPackColumn.Available);
            Press(Key.Down);
            scene.Page.Board.Cursor.IsOn(scene.Page.Board.Packs.Available[1]).Should().BeTrue("Down moves to bbb");
            Press(Key.Space);
            scene.Page.Board.Cursor.IsOn(scene.Page.Board.Packs.Chosen[0]).Should().BeTrue("the cursor goes with the pack");

            Press(Key.Left);
            scene.Page.Board.Cursor.IsOn(scene.Page.Board.Packs.Available[0]).Should().BeTrue();
            Press(Key.Enter);
            scene.Page.Board.Packs.Available.Count.Should().Be(0);

            Press(Key.Tab);
            Press(Key.Tab);
            Press(Key.Tab, shift: true);
            Press(Key.Tab);
            Press(Key.Tab);
            left.Should().BeFalse();
            Press(Key.Enter); // Done: after the chosen column come the pack folder, Refresh and Done

            left.Should().BeTrue();
            ModToggleStore.Read(mods).LoadOrder.Should().Equal("aaa", "bbb");

            Press(Key.Tab, shift: true);
            Press(Key.Tab, shift: true);
            Press(Key.Tab, shift: true);
            scene.Page.Board.Cursor.Column.Should().Be(ModPackColumn.Chosen);
            bool[] button = new bool[8];
            button[(int)MouseButton.Left] = true;
            Vector2 search = new(640f, 70f);
            mouse = new MouseSnapshot(search, search, Vector2.Zero, button, new bool[8]);
            scene.Update(context, 0.016);
            scene.Page.Board.Cursor.Column.Should().Be(ModPackColumn.None, "the search box has the keys now");

            // With the keys nowhere, backwards leads to the last stop, Done.
            mouse = new MouseSnapshot(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], button);
            scene.Update(context, 0.016);
            Vector2 nowhere = new(10f, 10f);
            mouse = new MouseSnapshot(nowhere, nowhere, Vector2.Zero, button, new bool[8]);
            scene.Update(context, 0.016);
            mouse = new MouseSnapshot(nowhere, nowhere, Vector2.Zero, new bool[8], button);
            scene.Update(context, 0.016);
            left = false;
            Press(Key.Tab, shift: true);
            Press(Key.Enter);
            left.Should().BeTrue("Done is the last stop");
        }
        finally
        {
            await session.DisposeAsync().ConfigureAwait(true);
            Directory.Delete(mods, recursive: true);
        }
    }

    [Theory]
    [InlineData(0.38, true)]
    [InlineData(0.42, false)]
    public async Task ModsScene_TwoClicksOnARow_ChooseThePackWithinTheSharedDoubleClickTime(double apart, bool chosen)
    {
        string mods = Path.Combine(Path.GetTempPath(), $"carbon-mods-clicks-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(Path.Combine(mods, "aaa"));
        await File.WriteAllTextAsync(
            Path.Combine(mods, "aaa", "mod.json"), """{"id":"aaa","name":"aaa","version":"1.0.0","enabled":false}""").ConfigureAwait(true);
        _ = GameText.Initialize("en");
        IWorldSession session = QuietWorld.For<IWorldSession>();
        IInputState input = Substitute.For<IInputState>();
        input.Keyboard.Returns(new KeyboardSnapshot(new bool[512], new bool[512]));
        MouseSnapshot mouse = new(Vector2.Zero, Vector2.Zero, Vector2.Zero, new bool[8], new bool[8]);
        input.Mouse.Returns(_ => mouse);
        using IGameWindow window = Substitute.For<IGameWindow>();
        window.Width.Returns(1280);
        window.Height.Returns(720);
        window.Input.Returns(input);
        using ISceneDirector director = Substitute.For<ISceneDirector>();
        SceneContext context = new(window, new Camera2D(1280f, 720f), director);
        using MenuFlow flow = new MenuFlowBuilder
        {
            Session = session,
            Options = new DesktopOptions { ModsDirectory = mods },
            Camera = new Camera2D(1280f, 720f),
            Accounts = Substitute.For<IRememberedAccountStore>(),
            Servers = ServerDirectory.FromIni(null, "127.0.0.1", 7777),
            Probe = new DummyProbe(),
        }.Build();
        using ModsScene scene = new(flow);

        void Click(Vector2 at, double dt)
        {
            bool[] down = new bool[8];
            down[(int)MouseButton.Left] = true;
            mouse = new MouseSnapshot(at, at, Vector2.Zero, down, new bool[8]);
            scene.Update(context, dt);
        }

        try
        {
            scene.Enter(context);
            scene.Update(context, 0.016);
            RectangleF emblem = scene.Page.Board.AvailableEmblemRect(0);
            Vector2 name = new(emblem.Right + 150f, emblem.Y + (emblem.Height * 0.5f));

            Click(name, 0.016);
            Click(name, apart);

            scene.Page.Board.Packs.Available.Count.Should().Be(chosen ? 0 : 1);
        }
        finally
        {
            await session.DisposeAsync().ConfigureAwait(true);
            Directory.Delete(mods, recursive: true);
        }
    }

    [Fact]
    public void DoubleClickKey_OfAServersPackAndALocalOneWithOneId_TellsThemApart()
    {
        SettingsModState state = new();
        state.SetForTesting(
            "mods",
            [new ServerModSummary("pack", "Pack", "1.0.0")],
            [new LocalModListItem("pack", "Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false)],
            isConnected: true);
        ModPackList packs = new(state);
        packs.Sync(string.Empty);
        DoubleClickTracker<(string Id, ModPackEmblemKind Kind)> clicks = default;

        clicks.Click(packs.Chosen[0].Identity, 1f).Should().BeFalse();

        clicks.Click(packs.Chosen[1].Identity, 1.1f).Should().BeFalse("the server's pack is another row");
        clicks.Click(packs.Chosen[1].Identity, 1.2f).Should().BeTrue();
    }

    [Fact]
    public void ModPackCursor_WithALocalAndAServerRowOfOnePack_TellsThemApart()
    {
        SettingsModState state = new();
        state.SetForTesting(
            "mods",
            [new ServerModSummary("pack", "Pack", "1.0.0")],
            [new LocalModListItem("pack", "Pack", "1.0.0", isEnabled: true, manifestEnabled: true, hasAssets: true, hasConfig: false, hasScripts: false)],
            isConnected: true);
        ModPackList packs = new(state);
        packs.Sync(string.Empty);
        ModPackCursor cursor = new(packs);

        cursor.Enter(ModPackColumn.Chosen);
        cursor.Move(1);
        cursor.IsOn(packs.Chosen[0]).Should().BeFalse("the cursor is on the server's row");
        cursor.IsOn(packs.Chosen[1]).Should().BeTrue();
        cursor.Activate().Should().BeFalse("the server's pack is locked");
        state.LocalMods[0].IsEnabled.Should().BeTrue();

        cursor.Move(1);
        cursor.IsOn(packs.Chosen[2]).Should().BeTrue("Down reaches the default pack");
    }

    // The row the mod lists show for one pack.
    private static ModPackRow Row(ModPackList packs, string id)
    {
        packs.Sync(string.Empty);
        return packs.Available.Concat(packs.Chosen).Single(row => row.Id == id);
    }

    [Fact]
    public void ModAssetSyncBannerWidget_And_ModPackIconCache_ShouldHandleProgressOffsetAndMissingIconsSafely()
    {
        ModAssetSyncBannerWidget banner = new();
        banner.IsVisible.Should().BeFalse();

        banner.Update(new ModAssetSyncProgress(true, 3, 10, 300, 1000), frameDt: 0.016f);
        banner.IsVisible.Should().BeTrue();
        banner.Text.Should().Contain("3/10").And.Contain("30%");

        banner.Update(new ModAssetSyncProgress(true, 4, 10, 400, 1000), frameDt: 0.016f);
        banner.Text.Should().Contain("4/10");

        using ModPackIconCache cache = new();
        cache.GetOrLoad(null, null).Should().BeNull();
        cache.GetOrLoad(null, "nonexistent_pack.png").Should().BeNull();
    }

    private sealed class DummyProbe : IServerProbe
    {
        public Task<TimeSpan?> ProbeAsync(GameServer server, CancellationToken ct) =>
            new TaskCompletionSource<TimeSpan?>().Task;
    }
}

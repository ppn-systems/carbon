// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Composition;
using Carbon.Desktop.Hud.Crafting;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Inventory;
using Carbon.Desktop.Hud.ItemCells.Cards;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Graphics.Scenes.Base;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Abstractions;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class UiSkinLayoutArchitectureTests
{
    [Fact]
    public void StandalonePlayerModals_ShouldCenterWithoutTabsOrCloseButtonsAndStayWithinViewport()
    {
        IWorldSession quiet = QuietWorld.Session();
        using HudOverlayRenderer hud = new(quiet, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty), Substitute.For<IVectorArtLibrary>(), new HudUiState());
        InventoryModalWidget bag = hud.InventoryTab.Widget;
        CraftingModalWidget crafting = new(quiet, quiet, quiet, quiet, new ItemCardFactory(quiet, quiet));
        ClassSkillsModalWidget skills = new(quiet, quiet);

        (int Width, int Height)[] viewports =
        [
            (1280, 720),
            (1600, 900),
            (1920, 1080),
            (2560, 1440),
        ];

        foreach ((int vw, int vh) in viewports)
        {
            PlayerModalLayout compact = PlayerModalTabs.ComputeCompactLayout(vw, vh);
            PlayerModalLayout craftingLayout = PlayerModalTabs.ComputeCraftingLayout(vw, vh);
            PlayerModalLayout skillsLayout = PlayerModalTabs.ComputeSkillsLayout(vw, vh);
            compact.PanelH.Should().BeLessThanOrEqualTo(vh);
            compact.PanelW.Should().BeLessThanOrEqualTo(vw);
            craftingLayout.PanelH.Should().BeLessThanOrEqualTo(vh);
            craftingLayout.PanelW.Should().BeLessThanOrEqualTo(vw);
            skillsLayout.PanelH.Should().BeLessThanOrEqualTo(vh);
            skillsLayout.PanelW.Should().BeLessThanOrEqualTo(vw);

            PlayerModalLayout inventory = InventoryModalLayout.Compute(vw, vh, showCreativeCatalog: false);
            (PlayerModalLayout Layout, Func<Vector2, bool> Contains)[] compactChecks =
            [
                (inventory, p => bag.ContainsPoint(p, vw, vh)),
                (compact, p => CharacterSheetModalWidget.ContainsPoint(p, vw, vh)),
            ];
            foreach ((PlayerModalLayout window, Func<Vector2, bool> contains) in compactChecks)
            {
                contains(new Vector2(window.Ox + 4f, window.Oy + 4f)).Should().BeTrue();
                contains(new Vector2(window.Ox + window.PanelW - 4f, window.Oy + window.PanelH - 4f)).Should().BeTrue();
                contains(new Vector2(window.Ox + (window.PanelW * 0.5f), window.Oy - 8f)).Should().BeFalse("no tab bar sits above standalone windows");
                contains(new Vector2(window.Ox - 4f, window.Oy + (window.PanelH * 0.5f))).Should().BeFalse();
                contains(new Vector2(window.Ox + (window.PanelW * 0.5f), window.Oy + window.PanelH + 4f)).Should().BeFalse();
            }

            crafting.ContainsPoint(new Vector2(craftingLayout.Ox + 4f, craftingLayout.Oy + 4f), vw, vh).Should().BeTrue();
            crafting.ContainsPoint(new Vector2(craftingLayout.Ox + craftingLayout.PanelW - 4f, craftingLayout.Oy + craftingLayout.PanelH - 4f), vw, vh).Should().BeTrue();
            crafting.ContainsPoint(new Vector2(craftingLayout.Ox + (craftingLayout.PanelW * 0.5f), craftingLayout.Oy - 8f), vw, vh).Should().BeFalse("no tab bar sits above standalone windows");
            crafting.ContainsPoint(new Vector2(craftingLayout.Ox - 4f, craftingLayout.Oy + (craftingLayout.PanelH * 0.5f)), vw, vh).Should().BeFalse();
            crafting.ContainsPoint(new Vector2(craftingLayout.Ox + (craftingLayout.PanelW * 0.5f), craftingLayout.Oy + craftingLayout.PanelH + 4f), vw, vh).Should().BeFalse();

            skills.ContainsPoint(new Vector2(skillsLayout.Ox + 4f, skillsLayout.Oy + 4f), vw, vh).Should().BeTrue();
            skills.ContainsPoint(new Vector2(skillsLayout.Ox + skillsLayout.PanelW - 4f, skillsLayout.Oy + skillsLayout.PanelH - 4f), vw, vh).Should().BeTrue();
            skills.ContainsPoint(new Vector2(skillsLayout.Ox + (skillsLayout.PanelW * 0.5f), skillsLayout.Oy - 8f), vw, vh).Should().BeFalse("no tab bar sits above standalone windows");
            skills.ContainsPoint(new Vector2(skillsLayout.Ox - 4f, skillsLayout.Oy + (skillsLayout.PanelH * 0.5f)), vw, vh).Should().BeFalse();
            skills.ContainsPoint(new Vector2(skillsLayout.Ox + (skillsLayout.PanelW * 0.5f), skillsLayout.Oy + skillsLayout.PanelH + 4f), vw, vh).Should().BeFalse();

            RectangleF hotbar0 = InventoryModalLayout.GetSlotRect(in inventory, 0);
            RectangleF hotbar8 = InventoryModalLayout.GetSlotRect(in inventory, 8);
            hotbar0.X.Should().Be(inventory.ContentX);
            hotbar8.Right.Should().Be(inventory.ContentX + inventory.ContentW);
            hotbar0.Bottom.Should().Be(inventory.ContentY + inventory.ContentH);
        }
    }

    [Fact]
    public void SceneDirectorAndCameraRig_ShouldKeepViewportAndWorldToScreenAlignedAfterResizeAndSceneSwap()
    {
        int width = 1280;
        int height = 720;
        IGameWindow fakeWindow = Substitute.For<IGameWindow>();
        fakeWindow.Width.Returns(_ => width);
        fakeWindow.Height.Returns(_ => height);

        Camera2D camera = new(1280f, 720f);
        using SceneDirector sceneStack = new(fakeWindow, camera);
        using StubScene initialScene = new();
        sceneStack.ChangeScene(initialScene);

        // Simulate window maximize while still on Login / Character Select (scenes that do not override Resize).
        width = 1920;
        height = 1017;
        sceneStack.Resize(width, height);
        camera.ViewportSize.Should().Be(new Vector2(1920f, 1017f));

        // Swap to a new scene and verify Camera2D retains synchronized framebuffer dimensions.
        using StubScene worldScene = new();
        sceneStack.ChangeScene(worldScene);
        CameraRig2D rig = new(camera, macroView: false);
        rig.Update(new Vector2(3600f, 15900f), insideBuilding: false, default, 0.016f);

        Vector2 monsterWorld = new(3420f, 15840f);
        Vector2 screenPt = camera.WorldToScreen(in monsterWorld);

        Vector4 clip = Vector4.Transform(new Vector4(monsterWorld.X, monsterWorld.Y, 0f, 1f), camera.ViewProjectionMatrix);
        float expectedX = ((clip.X / clip.W) + 1f) * 0.5f * 1920f;
        float expectedY = (1f - (clip.Y / clip.W)) * 0.5f * 1017f;

        screenPt.X.Should().BeApproximately(expectedX, 0.01f);
        screenPt.Y.Should().BeApproximately(expectedY, 0.01f);
        camera.ScreenToWorld(in screenPt).X.Should().BeApproximately(monsterWorld.X, 0.05f);
        camera.ScreenToWorld(in screenPt).Y.Should().BeApproximately(monsterWorld.Y, 0.05f);
    }

    [Fact]
    public void UiSettings_ShouldRoundTripThroughSettingsIni()
    {
        string tempCfg = Path.Combine(Path.GetTempPath(), $"carbon-ui-settings-{Guid.NewGuid():N}.cfg");
        try
        {
            SettingsFiles.Write(tempCfg, s => (s.Display.ShowMinimap, s.Display.ShowCombatNumbers, s.Display.CameraZoomPreset) = (false, false, 0));

            UiSettings loaded = SettingsFiles.Load(tempCfg);
            loaded.Display.ShowMinimap.Should().BeFalse();
            loaded.Display.ShowCombatNumbers.Should().BeFalse();
            loaded.Display.CameraZoomPreset.Should().Be(0);
        }
        finally
        {
            if (File.Exists(tempCfg))
            {
                File.Delete(tempCfg);
            }
        }
    }

    private sealed class StubScene : GameScene;
}

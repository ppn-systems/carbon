// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Tests.Fakes;
using System.IO;
using System.Numerics;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class PowerRealmHudTests
{
    [Fact]
    public void ClassSkillsModalWidget_TrySwitchTab_TogglesPassiveAndActiveTabs()
    {
        ClassSkillsModalWidget widget = new();
        PlayerModalLayout layout = PlayerModalTabs.ComputeSkillsLayout(1280, 720);
        RectangleF passiveTab = ClassSkillsLayout.GetTabRect(in layout, 1);
        RectangleF activeTab = ClassSkillsLayout.GetTabRect(in layout, 0);

        widget.TrySwitchTab(CenterOf(passiveTab), 1280, 720).Should().BeTrue();
        widget.TrySwitchTab(CenterOf(activeTab), 1280, 720).Should().BeTrue();
        widget.TrySwitchTab(Vector2.Zero, 1280, 720).Should().BeFalse();
    }

    [Fact]
    public void UiSettings_ShowRealmTitles_RoundTripsThroughStore()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"carbon-realm-settings-{System.Guid.NewGuid():N}.ini");
        try
        {
            SettingsFiles.Write(tempPath, s => s.Display.ShowRealmTitles = false);

            UiSettings loaded = SettingsFiles.Load(tempPath);
            loaded.Display.ShowRealmTitles.Should().BeFalse();
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Fact]
    public void CameraRig2D_IndoorRoom_KeepsPlayerHeadAndFeetInsideViewportAtCappedZoom()
    {
        Camera2D camera = new(1280f, 720f);
        CameraRig2D rig = new(camera, macroView: false);
        rig.SetZoom(2.40f);

        RectangleF forgeRoom = new(-160f, -120f, 320f, 240f);
        Vector2 playerNearTopWall = new(-90f, -108f);

        for (int i = 0; i < 60; i++)
        {
            rig.Update(playerNearTopWall, insideBuilding: true, in forgeRoom, 0.05f);
        }

        camera.Zoom.Should().BeLessThanOrEqualTo(2.35f);
        Vector2 headWorld = new(playerNearTopWall.X, playerNearTopWall.Y - 36f);
        Vector2 feetWorld = new(playerNearTopWall.X, playerNearTopWall.Y + 12f);
        Vector2 headScreen = camera.WorldToScreen(in headWorld);
        Vector2 feetScreen = camera.WorldToScreen(in feetWorld);

        headScreen.Y.Should().BeGreaterThanOrEqualTo(0f);
        feetScreen.Y.Should().BeLessThanOrEqualTo(720f);
    }

    [Fact]
    public void CameraRig2D_Outdoor_UsesUserZoomAndFollowsPlayer()
    {
        Camera2D camera = new(1280f, 720f);
        CameraRig2D rig = new(camera, macroView: false);
        rig.SetZoom(2.40f);

        Vector2 playerPos = new(500f, -250f);
        rig.Update(playerPos, insideBuilding: false, RectangleF.Empty, 0.05f);

        camera.Zoom.Should().BeApproximately(2.40f, 0.001f);
        camera.Position.Should().Be(playerPos);
    }

    private static Vector2 CenterOf(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}

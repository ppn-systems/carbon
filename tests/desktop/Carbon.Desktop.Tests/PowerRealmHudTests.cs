// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading.Tasks;
using System.IO;
using System.Numerics;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Hud.Character;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Camera;
using Carbon.Graphics.Batching.Common;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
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
    public async Task AttributeUpgradePopupWidget_OpensAndSelectsChoice10()
    {
        AttributeUpgradePopupWidget popup = new();
        popup.Open(PrimaryAttributeId.MaxHealth);
        popup.ActiveAttribute.Should().Be(PrimaryAttributeId.MaxHealth);

        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        float leftW = System.MathF.Round(248f * layout.Scale);
        float gap = System.MathF.Round(12f * layout.Scale);
        RectangleF rightCard = new(layout.ContentX + leftW + gap, layout.ContentY, layout.ContentW - leftW - gap, layout.ContentH);
        RectangleF popupRect = AttributeUpgradePopupWidget.GetPopupRect(in rightCard, layout.Scale);
        RectangleF choice10 = AttributeUpgradePopupWidget.GetChoiceRect(in popupRect, 1, layout.Scale);

        byte[] progBytes = await File.ReadAllBytesAsync(RepositoryPaths.ConfigFile("progression.json")).ConfigureAwait(true);
        SyncedProgressionConfig synced = new();
        synced.Apply(new ConfigCatalog(1, [new ConfigCatalogEntry("progression", ConfigContentHash.Compute(progBytes), 1, progBytes)])).Should().BeTrue();

        SubstituteWorldSession world = new();
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable scope = world.ConfigureAwait(true);
        world.Inner.Progression.Returns(synced);
        world.Inner.LocalPlayerPower.Returns(1_000_000UL);
        world.Inner.LocalPlayerPotential.Returns(10_000_000UL);

        popup.TryHitTestChoice(CenterOf(choice10), world, in layout, in rightCard, out PrimaryAttributeId attr, out ushort amount)
            .Should().BeTrue();
        attr.Should().Be(PrimaryAttributeId.MaxHealth);
        amount.Should().Be(10);
        popup.ActiveAttribute.Should().BeNull();
    }

    [Fact]
    public void CharacterSheetModalWidget_ScrollsToSpecialAttributesAndClampsPopupChoices()
    {
        Carbon.Progression.Config.ProgressionConfig cfg = Carbon.Progression.Config.ProgressionConfig.LoadShippedDefaults();
        System.Span<ushort> choices = stackalloc ushort[3];
        int count = AttributeUpgradePopupWidget.ResolveChoices(cfg, PrimaryAttributeId.MaxStamina, 15U, 200_000_000_000UL, choices);
        count.Should().Be(2);
        choices[0].Should().Be(1);
        choices[1].Should().Be(5);

        int coreTier1Count = AttributeUpgradePopupWidget.ResolveChoices(cfg, PrimaryAttributeId.MaxHealth, 0U, 100UL, choices);
        coreTier1Count.Should().Be(3);
        choices[0].Should().Be(1);
        choices[1].Should().Be(10);
        choices[2].Should().Be(25);

        int specialTier1Count = AttributeUpgradePopupWidget.ResolveChoices(cfg, PrimaryAttributeId.MaxStamina, 0U, 100UL, choices);
        specialTier1Count.Should().Be(2);
        choices[0].Should().Be(1);
        choices[1].Should().Be(2);

        CharacterSheetModalWidget sheet = new();
        sheet.Scroll(3);
        sheet.ScrollOffset.Should().Be(3);

        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF lastRowPlus = CharacterSheetModalWidget.GetStatPlusRectForTesting(in layout, CharacterSheetModalWidget.VisibleAttributeRows - 1);
        sheet.TryHitTestStatPlusButton(CenterOf(lastRowPlus), 1280, 720, out PrimaryAttributeId hitAttr).Should().BeTrue();
        hitAttr.Should().Be(PrimaryAttributeId.Agility);
    }

    [Fact]
    public async Task CharacterSheetModalWidget_RespecButtonAndConfirmPopup_ComputesExactRefundAndConfirmsWhenEligible()
    {
        Carbon.Progression.Config.ProgressionConfig cfg = Carbon.Progression.Config.ProgressionConfig.LoadShippedDefaults();
        byte[] progBytes = await File.ReadAllBytesAsync(RepositoryPaths.ConfigFile("progression.json")).ConfigureAwait(true);
        SyncedProgressionConfig synced = new();
        synced.Apply(new ConfigCatalog(1, [new ConfigCatalogEntry("progression", ConfigContentHash.Compute(progBytes), 1, progBytes)])).Should().BeTrue();

        SubstituteWorldSession world = new();
        await using System.Runtime.CompilerServices.ConfiguredAsyncDisposable scope = world.ConfigureAwait(true);
        world.Inner.Progression.Returns(synced);
        world.Inner.GetAttributePoints(PrimaryAttributeId.Attack).Returns(4U);
        world.Inner.GetAttributePoints(PrimaryAttributeId.MaxHealth).Returns(6U);
        world.Inner.IsLocalPlayerCreative.Returns(false);

        ulong expectedRefund =
            cfg.GetAttributeCost(PrimaryAttributeId.Attack).ComputeBatchCost(0U, 4U) +
            cfg.GetAttributeCost(PrimaryAttributeId.MaxHealth).ComputeBatchCost(0U, 6U);
        RespecConfirmPopupWidget.ComputeRefundPotential(world, cfg).Should().Be(expectedRefund);

        CharacterSheetModalWidget sheet = new();
        PlayerModalLayout layout = PlayerModalTabs.ComputeCompactLayout(1280, 720);
        RectangleF respecBtn = CharacterSheetModalWidget.GetRespecButtonRectForTesting(in layout);
        sheet.TryHitTestRespecButton(CenterOf(respecBtn), 1280, 720).Should().BeTrue();

        sheet.OpenRespecPopup();
        sheet.IsRespecPopupOpen.Should().BeTrue();

        RectangleF popupRect = RespecConfirmPopupWidget.GetPopupRect(in layout);
        RectangleF confirmBtn = RespecConfirmPopupWidget.GetConfirmButtonRect(in popupRect, layout.Scale);
        RectangleF cancelBtn = RespecConfirmPopupWidget.GetCancelButtonRect(in popupRect, layout.Scale);

        // Without elixir in Survival mode, clicking Confirm stays open and does not confirm.
        sheet.TryHitTestRespecPopup(CenterOf(confirmBtn), world, 1280, 720, out bool confirmedWithoutItem).Should().BeTrue();
        confirmedWithoutItem.Should().BeFalse();
        sheet.IsRespecPopupOpen.Should().BeTrue();

        // In Creative mode (or when owning an elixir), clicking Confirm closes and confirms.
        world.Inner.IsLocalPlayerCreative.Returns(true);
        sheet.TryHitTestRespecPopup(CenterOf(confirmBtn), world, 1280, 720, out bool confirmedCreative).Should().BeTrue();
        confirmedCreative.Should().BeTrue();
        sheet.IsRespecPopupOpen.Should().BeFalse();

        // Cancel button dismisses without confirming.
        sheet.OpenRespecPopup();
        sheet.TryHitTestRespecPopup(CenterOf(cancelBtn), world, 1280, 720, out bool cancelled).Should().BeTrue();
        cancelled.Should().BeFalse();
        sheet.IsRespecPopupOpen.Should().BeFalse();
    }

    [Fact]
    public void UiSettings_ShowRealmTitles_RoundTripsThroughStore()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), $"carbon-realm-settings-{System.Guid.NewGuid():N}.ini");
        try
        {
            UiSettings original = new() { ShowRealmTitles = false };
            original.Save(tempPath);

            UiSettings loaded = UiSettings.LoadOrDefault(tempPath);
            loaded.ShowRealmTitles.Should().BeFalse();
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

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
using Carbon.Desktop.Tests.Fakes;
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

    private static Vector2 CenterOf(in RectangleF rect) => new(rect.X + (rect.Width * 0.5f), rect.Y + (rect.Height * 0.5f));
}

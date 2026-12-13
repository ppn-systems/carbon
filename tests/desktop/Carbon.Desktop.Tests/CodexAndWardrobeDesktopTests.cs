// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using Carbon.Configuration.Catalog;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Settings;
using FluentAssertions;
using Silk.NET.Input;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class CodexAndWardrobeDesktopTests
{
    [Fact]
    public void ControlBindings_CodexIsBoundToJ_AndPresentInMenus()
    {
        ControlBindings.Codex.Key.Should().Be(Key.J);
        ControlBindings.Menus.ToArray().Should().Contain(ControlBindings.Codex);
    }

    [Fact]
    public void CosmeticSlotIds_ResolveVisualItemId_HandlesNoneHiddenAndVanity()
    {
        CosmeticSlotIds.ResolveVisualItemId(105, CosmeticSlotIds.None).Should().Be(105);
        CosmeticSlotIds.ResolveVisualItemId(105, CosmeticSlotIds.Hidden).Should().Be(0);
        CosmeticSlotIds.ResolveVisualItemId(105, 220).Should().Be(220);
        CosmeticSlotIds.ResolveVisualItemId(0, 220).Should().Be(220);
    }

    [Fact]
    public void CodexTitleKeys_AllTwelveTitlesMapToNonEmptyKeys()
    {
        for (ushort id = 1; id <= CodexTitleKeys.MaxTitleId; id++)
        {
            CodexTitleKeys.GetNameKey(id).Should().NotBeNullOrEmpty();
            CodexTitleKeys.GetRequirementKey(id).Should().NotBeNullOrEmpty();
        }

        CodexTitleKeys.GetNameKey(0).Should().BeEmpty();
        CodexTitleKeys.GetNameKey(99).Should().BeEmpty();
    }

    [Fact]
    public void CodexModalLayout_TabAndCloseHitTesting_WorksWithinViewport()
    {
        CodexModalLayout layout = CodexModalLayout.Compute(1280, 720);
        CodexModalLayout.Contains(new Vector2(640f, 360f), 1280, 720).Should().BeTrue();
        CodexModalLayout.HitClose(
            new Vector2(layout.CloseButton.X + 4f, layout.CloseButton.Y + 4f),
            1280,
            720).Should().BeTrue();
    }

    [Fact]
    public void SyncedMonsterCatalog_ParsesShippedMonstersJson()
    {
        string? dir = AppContext.BaseDirectory;
        string? path = null;
        while (dir is not null)
        {
            string candidate = Path.Combine(dir, "resources", "config", "monsters.json");
            if (File.Exists(candidate))
            {
                path = candidate;
                break;
            }

            dir = Directory.GetParent(dir)?.FullName;
        }

        path.Should().NotBeNull();
        ConfigCatalog catalog = new(
            1u,
            [new ConfigCatalogEntry("monsters", 1UL, 0u, File.ReadAllBytes(path!))]);

        SyncedMonsterCatalog synced = new();
        synced.Apply(catalog).Should().BeTrue();
        synced.Current.Count.Should().BeGreaterThanOrEqualTo(45);
    }
}

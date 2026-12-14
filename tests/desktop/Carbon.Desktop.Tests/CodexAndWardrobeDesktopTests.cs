// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Carbon.Configuration.Catalog;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Desktop.Abstractions.World.Codex;
using Carbon.Desktop.Hud.Codex;
using Carbon.Desktop.Hud.Settings;
using Carbon.Items.Catalog;
using Carbon.Maps.Biomes;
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
    public void CodexView_TracksKillsBiomesAndItems()
    {
        CodexView view = new(
            1u << (byte)BiomeKind.Cavern,
            new Dictionary<ushort, uint> { [134] = 5U },
            [201],
            new Dictionary<ushort, ushort[]>());

        view.IsBiomeDiscovered(BiomeKind.Cavern).Should().BeTrue();
        view.GetKillCount(134).Should().Be(5U);
        view.IsItemDiscovered(201).Should().BeTrue();
    }

    [Fact]
    public void CodexCompendiumFilter_All_IncludesAllNonNoneItemCategories()
    {
        ItemRules rules = ItemRules.LoadShippedDefaults();
        int count = 0;
        foreach (Carbon.Items.Definitions.ItemCatalogEntry entry in rules.ItemCatalog.All)
        {
            if (entry.Id is > 0U and <= ushort.MaxValue &&
                CodexCompendiumPage.MatchesFilter(entry.Category, CodexCompendiumFilter.All))
            {
                count++;
            }
        }

        count.Should().BeGreaterThan(81);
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

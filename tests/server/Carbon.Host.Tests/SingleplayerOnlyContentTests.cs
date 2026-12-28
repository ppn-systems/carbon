// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Linq;
using System.Text;
using Carbon.Configuration.Catalog;
using Carbon.Economy;
using Carbon.Host.Configuration;
using Carbon.Infrastructure.Config;
using Carbon.Progression.Achievements;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The shipped content as a public server reads it: without what only a singleplayer world has (ADR-201).</summary>
public sealed class SingleplayerOnlyContentTests
{
    [Fact]
    public void ShippedContent_OfAPublicServer_LoadsWithoutTheHornItsRecipeOrAReferenceToThem()
    {
        string directory = GameEconomy.FindConfigDirectory(AppContext.BaseDirectory)!;
        GameConfigStore local = GameConfigStore.Load(directory);
        GameConfigStore store = GameConfigStore.Load(
            directory, rewrite: documents => SingleplayerOnlyEntries.OmitFrom(documents, directory));

        // Every reference is checked as a server checks it at its start.
        ServerGameConfig game = ServerGameConfig.Load(store.Catalog);
        _ = AchievementCatalog.LoadFromJson(Encoding.UTF8.GetString(store.Catalog.GetUtf8(AchievementCatalog.DocumentName)));
        _ = store.Reload();

        game.Economy.ItemRules.HasBossHorn.Should().BeFalse();
        game.Economy.ItemRules.ItemCatalog.TryGet(532U, out _).Should().BeFalse();
        foreach (string name in store.Entries.Select(static e => e.Name))
        {
            Encoding.UTF8.GetString(store.Catalog.GetUtf8(name)).Should().NotContain("titan_horn", "{0} is served", name);
        }

        Encoding.UTF8.GetString(local.Catalog.GetUtf8("items")).Should().Contain("titan_horn");
    }
}

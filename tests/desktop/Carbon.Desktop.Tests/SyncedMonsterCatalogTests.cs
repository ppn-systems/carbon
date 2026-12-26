// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Text;
using Carbon.Configuration;
using Carbon.Configuration.Catalog;
using Carbon.Creatures.Definitions;
using Carbon.Desktop.Abstractions.Configuration.Synced;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class SyncedMonsterCatalogTests
{
    [Fact]
    public void Apply_AValueOfTheNewDocumentIsRefused_KeepsTheCatalog()
    {
        string shipped = File.ReadAllText(Path.Combine(RepositoryPaths.ConfigDirectory, "monsters.json"));
        SyncedMonsterCatalog synced = new();
        synced.Apply(Catalog(1, shipped)).Should().BeTrue();
        MonsterCatalog first = synced.Current;

        string refused = shipped.Replace("\"lootTableId\": \"golem\"", "\"lootTableId\": \"\"", StringComparison.Ordinal);
        refused.Should().NotBe(shipped);

        synced.Apply(Catalog(2, refused)).Should().BeFalse();
        synced.Current.Should().BeSameAs(first);
    }

    private static ConfigCatalog Catalog(uint version, string monsters)
    {
        byte[] utf8 = Encoding.UTF8.GetBytes(monsters);
        return new ConfigCatalog(version, [new ConfigCatalogEntry("monsters", ConfigContentHash.Compute(utf8), 1, utf8)]);
    }
}

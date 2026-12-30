// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Economy.WorldBoss;
using Carbon.Items.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

/// <summary>ADR-170 D4: a key left out of <c>world_boss.json</c> has the declared default, which its rules judge.</summary>
public sealed class WorldBossLeftOutKeyTests
{
    [Theory]
    [InlineData("species", "*at least three species*")]
    [InlineData("species.0.material", "*unknown item ''*")]
    [InlineData("species.0.signature", "*unknown item ''*")]
    [InlineData("materials", "*must start at stage 1*")]
    [InlineData("materials.0.items", "*band is empty*")]
    public void LoadFromJson_KeyLeftOut_IsRefusedWithTheDeclaredDefault(string path, string message)
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("items.json")));

        Action load = () => WorldBossTable.LoadFromJson(LeftOutKey.Without("world_boss.json", path), items);

        load.Should().Throw<InvalidDataException>().WithMessage(message);
    }

    [Fact]
    public void LoadFromJson_SpeciesMonsterLeftOut_GivesTheEmptyNameTheHostRefuses()
    {
        ItemCatalog items = ItemCatalog.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("items.json")));

        WorldBossTable table = WorldBossTable.LoadFromJson(LeftOutKey.Without("world_boss.json", "species.0.monster"), items);

        table.Settings.Species[0].Monster.Should().BeEmpty();
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Spawning;
using Carbon.Maps.Caverns.Kinds;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>Each kind of mine weighs up monsters that exist (ADR-194 D3).</summary>
public sealed class MineMonsterTests
{
    [Fact]
    public void EveryMonsterOfEveryKind_Exists()
    {
        MonsterCatalog catalog = CreatureTestData.LoadCatalog();
        List<string> known = [];
        foreach (MonsterDefinition definition in catalog.Definitions)
        {
            known.Add(definition.Id);
        }

        foreach (MineRow row in MineCatalog.Shipped.Rows)
        {
            known.Should().Contain(row.Monsters.Keys, $"the {row.Kind} mine names them");
        }
    }

    [Fact]
    public void EveryKind_HasATableOfItsOwn()
    {
        SpeciesSpawnTables tables = new(CreatureTestData.LoadCatalog(), CreatureTestData.LoadSpawning());

        foreach (MineRow row in MineCatalog.Shipped.Rows)
        {
            tables.Mine(row.Kind).Should().NotBeNull($"monsters live in the {row.Kind} mine");
        }
    }
}

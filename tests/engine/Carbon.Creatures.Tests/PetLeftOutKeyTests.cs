// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using Carbon.Creatures.Definitions;
using Carbon.Creatures.Pets;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Creatures.Tests;

/// <summary>ADR-170 D4: a species of <c>pets.json</c> with a key left out has the declared empty text, which is refused.</summary>
public sealed class PetLeftOutKeyTests
{
    [Theory]
    [InlineData("species.0.monster", "pets.json: unknown monster ''.")]
    [InlineData("species.0.trait", "pets.json: unknown trait ''.")]
    public void LoadFromJson_SpeciesKeyLeftOut_IsRefusedWithTheDeclaredDefault(string path, string message)
    {
        MonsterCatalog monsters = CreatureContent.LoadDefault().Catalog;

        Action load = () => PetRules.LoadFromJson(LeftOutKey.Without("pets.json", path), monsters);

        load.Should().Throw<InvalidDataException>().WithMessage(message);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Creatures.Definitions;
using Carbon.Economy.Loot;
using FluentAssertions;
using Xunit;

namespace Carbon.Economy.Tests;

public sealed class OpenEndedLevelTests
{
    [Fact]
    public void LootAndMonsterDefinitions_NameTheSameOpenLevel() =>
        LootEntry.OpenEndedLevel.Should().Be(MonsterDefinition.OpenEndedLevel);
}

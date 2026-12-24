// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Text.Json.Serialization;
using Carbon.Data.Abstractions;
using Carbon.Data.Registry;
using FluentAssertions;
using Xunit;

namespace Carbon.Data.Tests;

public sealed partial class DefinitionRegistryTests
{
    [Fact]
    public void DefinitionRegistry_DuplicateIds_ThrowsInvalidOperationException()
    {
        SampleDef[] duplicates = [new SampleDef(1, "oak"), new SampleDef(1, "birch")];

        Action act = () => _ = new DefinitionRegistry<uint, SampleDef>(duplicates);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void DefinitionRegistry_TryGetMissingAndEnumeration_WorkCleanly()
    {
        SampleDef[] items = [new SampleDef(1, "oak"), new SampleDef(2, "pine")];
        DefinitionRegistry<uint, SampleDef> registry = new(items);

        registry.TryGet(99, out SampleDef? none).Should().BeFalse();
        none.Should().BeNull();
        registry.All.Length.Should().Be(2);
        registry.All[0].Id.Should().Be(1U);
        registry.All[1].Code.Should().Be("pine");
    }

    public sealed record SampleDef(uint Id, string Code) : IDataDefinition<uint>;

    [JsonSerializable(typeof(SampleDef[]))]
    private sealed partial class SampleJsonContext : JsonSerializerContext;
}

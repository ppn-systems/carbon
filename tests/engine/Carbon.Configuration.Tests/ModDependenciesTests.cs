// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Configuration.Modding;
using FluentAssertions;
using Xunit;

namespace Carbon.Configuration.Tests;

public sealed class ModDependenciesTests
{
    private static ModNeed Pack(string id, params string[] needs) => new(id, needs);

    [Fact]
    public void FindLacking_APackThatLacksOne_SatisfiesNobody()
    {
        ModLack[] lacking = ModDependencies.FindLacking([Pack("addon", "base", "lib"), Pack("lib", "gone"), Pack("base")]);

        lacking.Select(lack => lack.Id).Should().Equal("lib", "addon");
        lacking[1].Cause.Should().Be("lib");
        lacking[1].Missing.Should().Equal("lib");
    }

    [Fact]
    public void FindLacking_SaysTheCauseItDroppedForAndEveryDependencyMissingInTheEnd()
    {
        ModLack[] lacking = ModDependencies.FindLacking([Pack("addon", "later", "never"), Pack("later", "never")]);

        ModLack addon = lacking.Single(lack => lack.Id == "addon");
        addon.Cause.Should().Be("never");
        addon.Missing.Should().Equal("later", "never");
    }

    [Fact]
    public void FindLacking_WhatIsAlsoThereAndACycleCount()
    {
        ModDependencies.FindLacking([Pack("addon", "server"), Pack("left", "right"), Pack("right", "left")], ["server"]).Should().BeEmpty();
    }
}

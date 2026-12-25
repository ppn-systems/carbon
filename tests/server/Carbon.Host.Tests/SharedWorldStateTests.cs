// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using Carbon.Abstractions.World.Sinks;
using Carbon.Application.World;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the worlds of one server share is one object, made before the first of them.</summary>
public sealed class SharedWorldStateTests
{
    [Fact]
    public void Directory_GivesEveryWorld_TheStateOfTheFirst()
    {
        WorldDirectory directory = TestWorld.CreateDirectory(Substitute.For<IWorldOutboundSink>(), static dependencies => dependencies);

        directory.Worlds.Select(world => world.Shared).Should().AllSatisfy(shared => shared.Should().BeSameAs(directory.Shared));
    }

    [Fact]
    public void Directory_GivesACavern_TheEntrancesOfTheGroundAboveIt()
    {
        WorldDirectory directory = TestWorld.CreateDirectory(Substitute.For<IWorldOutboundSink>(), static dependencies => dependencies);

        AuthoritativeWorld cavern = directory.Worlds.Single(world => world.WorldId == "caverns");
        AuthoritativeWorld overworld = directory.Worlds.Single(world => world.WorldId == "overworld");

        cavern.CaveResolver.Should().NotBeNull().And.BeSameAs(overworld.CaveResolver);
    }
}

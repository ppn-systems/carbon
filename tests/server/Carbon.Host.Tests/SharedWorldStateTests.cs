// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Application.World;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>What the worlds of one server share is one object, made before the first of them.</summary>
public sealed class SharedWorldStateTests
{
    [Fact]
    public void Directory_GivesEveryWorld_TheStateOfTheFirst()
    {
        WorldDirectory directory = TestWorld.CreateDirectory(new TestSinks(), static dependencies => dependencies);

        directory.Worlds.Select(world => world.Shared).Should().AllSatisfy(shared => shared.Should().BeSameAs(directory.Shared));
    }

    [Fact]
    public void Directory_GivesACavern_TheEntrancesOfTheGroundAboveIt()
    {
        WorldDirectory directory = TestWorld.CreateDirectory(new TestSinks(), static dependencies => dependencies);

        AuthoritativeWorld cavern = directory.Worlds.Single(world => world.WorldId == "caverns");
        AuthoritativeWorld overworld = directory.Worlds.Single(world => world.WorldId == "overworld");

        cavern.CaveResolver.Should().NotBeNull().And.BeSameAs(overworld.CaveResolver);
    }

    [Fact]
    public async Task Start_ReadsTheBuildRightsOnce_ForEveryWorld()
    {
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        await db.BuildPermissions.GrantAsync(1UL, 2UL);
        int reads = 0;
        db.BeforeReadHook = () => reads++;
        WorldDirectory directory = TestWorld.CreateDirectory(
            new TestSinks(), dependencies => dependencies with { BuildPermissions = db.BuildPermissions });

        await directory.InitializeAllFromStoreAsync(CancellationToken.None);

        reads.Should().Be(1);
        directory.Shared.BuildRights.Table.CanModify(2UL, 1UL).Should().BeTrue();
    }
}

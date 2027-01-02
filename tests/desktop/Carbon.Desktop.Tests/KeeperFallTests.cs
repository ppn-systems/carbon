// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Creatures.Definitions;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The keeper of the Root Fire burns as it falls and lies dark, in a dead look of its own.</summary>
public sealed class KeeperFallTests
{
    [Fact]
    public void Look_BurnsUntilItLandsAndIsDeadAfter()
    {
        RigOverlay dying = RigOverlay.Rage | RigOverlay.Fallen | RigOverlay.EliteCrown;

        KeeperFall.Look(dying, landed: false).Should().Be(RigOverlay.Rage | RigOverlay.EliteCrown);
        KeeperFall.Look(dying, landed: true).Should().Be(dying, "a dead look wins over rage where the art has one");
    }

    [Fact]
    public void Art_HasALookForTheDeadKeeper()
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;

        art.TryGetMonster(RootFireKeeper.ArchetypeId, out CompiledVectorRig? rig).Should().BeTrue();
        rig!.FallenArt.Should().NotBeNull("what burned has to go out");
    }
}

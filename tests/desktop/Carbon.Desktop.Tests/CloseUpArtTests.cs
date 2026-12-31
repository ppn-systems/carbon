// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compilation;
using Carbon.Desktop.VectorArt.Compiled;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What a drawing seen up close must keep: its views, and what lies on which side of them.</summary>
public sealed class CloseUpArtTests
{
    private const byte DeadTree = 7;

    private static readonly VectorArtLibrary s_art = VectorArtLibrary.LoadFromDirectory(VectorArtValidator.TryFindArtRootDirectory()!);

    [Fact]
    public void The_crypt_chest_has_a_drawing_of_itself_open()
    {
        s_art.TryGetStructure((byte)StructureKind.CryptChest, out CompiledStructureArt? chest).Should().BeTrue();

        chest!.OpenShapes.Should().NotBeEmpty();
    }

    [Fact]
    public void A_dead_tree_is_one_of_three()
    {
        s_art.TryGetProp(DeadTree, out CompiledPropArt? tree).Should().BeTrue();

        tree!.GroundBodies.Should().HaveCount(3);
    }
}

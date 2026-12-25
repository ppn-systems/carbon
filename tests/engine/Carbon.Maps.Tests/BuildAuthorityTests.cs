// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Maps.Building;
using Carbon.Maps.Building.Placement;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

/// <summary>ADR-136 D1: who asks, whose piece, whose floor, and the answer.</summary>
public sealed class BuildAuthorityTests
{
    private const ulong Asker = 1UL;
    private const ulong Truster = 2UL;
    private const ulong Stranger = 3UL;
    private const ulong Village = StructureOwners.Village;

    [Theory]
    [InlineData(false, Village, 0UL, BuildOutcomeCode.ProtectedSettlement)]
    [InlineData(true, Village, 0UL, BuildOutcomeCode.ProtectedSettlement)]
    [InlineData(false, Village, Asker, BuildOutcomeCode.ProtectedSettlement)]
    [InlineData(false, 0UL, 0UL, BuildOutcomeCode.Ok)]
    [InlineData(false, 0UL, Stranger, BuildOutcomeCode.Ok)]
    [InlineData(false, Asker, 0UL, BuildOutcomeCode.Ok)]
    [InlineData(false, Truster, 0UL, BuildOutcomeCode.Ok)]
    [InlineData(false, Truster, Stranger, BuildOutcomeCode.Ok)]
    [InlineData(false, Stranger, 0UL, BuildOutcomeCode.PermissionDenied)]
    [InlineData(false, Stranger, Asker, BuildOutcomeCode.Ok)]
    [InlineData(false, Stranger, Truster, BuildOutcomeCode.PermissionDenied)]
    [InlineData(true, Stranger, 0UL, BuildOutcomeCode.Ok)]
    public void Judge_AnswersByTheOrderOfTheRule(bool isOperator, ulong owner, ulong floorOwner, BuildOutcomeCode expected)
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1UL));
        BuildPermissionTable permissions = new();
        permissions.Grant(Truster, Asker);
        BuildAuthority authority = new(world.Buildings, world.Construction, permissions);

        authority.Judge(new BuildActor(Asker, 0, 0, 0, isOperator), owner, floorOwner).Should().Be(expected);
    }

    [Fact]
    public void Judge_AFactionAskingForItsOwnPiece_IsAllowed()
    {
        ChunkWorld2D world = new(new ProceduralWorldGenerator(1UL));
        BuildAuthority authority = new(world.Buildings, world.Construction, new BuildPermissionTable());

        authority.Judge(new BuildActor(Village, 0, 0, 0), Village, 0UL).Should().Be(BuildOutcomeCode.Ok);
    }
}

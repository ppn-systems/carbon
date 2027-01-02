// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Actors.Badges;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Maps.Data;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>A pet takes no harm in lava, but nothing is seen walking on top of it (ADR-227 D8).</summary>
public sealed class LavaPetFootingTests
{
    private const float Tile = 32f;

    [Fact]
    public void Remote_APetOverLava_IsDrawnSunkInItAsAWaderIs()
    {
        StillWorld world = new(generator: new UnderworldWorldGenerator(1337UL));
        RemoteEntityView pet = new(7UL, EntityKind.Pet, "cat", FindLava(world.ChunkWorld), Vector2.Zero, 6f, 20f, 20f);

        ActorFooting footing = ActorFooting.Remote(world.Figures(), in pet, art: null);

        footing.Wade.Should().Match<WadingRenderer.Wade>(wade => wade.IsWading && wade.InLava && wade.Sink > 0f);
        footing.IsGrounded.Should().BeFalse("no shadow lies on the lava under it");
    }

    private static Vector2 FindLava(ChunkWorld2D world)
    {
        for (int y = -300; y < 300; y += 3)
        {
            for (int x = -300; x < 300; x += 3)
            {
                if (world.Ground.PeekTile(x, y).IsLava)
                {
                    return TileSpace.Middle(x, y, Tile);
                }
            }
        }

        throw new InvalidOperationException("No lava near the origin.");
    }
}

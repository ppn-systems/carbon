// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Application.World.Actors;
using Carbon.Contracts.Entities.Presence;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class VillagerPlacerTests
{
    private const int CenterX = 40;
    private const int CenterY = 40;

    private readonly ChunkWorld2D _chunks = new(new ProceduralWorldGenerator(1337UL), 32f, 0.0008f);
    private readonly Dictionary<ulong, NpcActorProfile> _actors = [];

    [Fact]
    public void TryFindFreeBeside_OpenGround_TakesTheFirstTileTwoOut()
    {
        VillagerPlacer placer = this.Placer(standable: true);

        placer.TryFindFreeBeside(CenterX, CenterY, out int x, out int y).Should().BeTrue();

        (x, y).Should().Be((CenterX - 2, CenterY - 2));
    }

    [Fact]
    public void TryFindFreeBeside_ATileSomeoneLivesOn_TakesTheNext()
    {
        VillagerPlacer placer = this.Placer(standable: true);
        _actors[1UL] = new NpcActorProfile(
            EntityKind.Npc, 201, "Guard", 1, new Vector2((CenterX - 1.5f) * 32f, (CenterY - 1.5f) * 32f), 1f, 0f, 8f, 0f, 0U);

        placer.TryFindFreeBeside(CenterX, CenterY, out int x, out int y).Should().BeTrue();

        (x, y).Should().Be((CenterX - 1, CenterY - 2));
    }

    [Fact]
    public void TryFindFreeBeside_NoGroundToStandOn_FindsNone()
    {
        VillagerPlacer placer = this.Placer(standable: false);

        placer.TryFindFreeBeside(CenterX, CenterY, out _, out _).Should().BeFalse();
        placer.IsStandable(CenterX, CenterY).Should().BeFalse();
    }

    // Every tile out to the search's reach is set, so the generated ground plays no part.
    private VillagerPlacer Placer(bool standable)
    {
        _chunks.UpdateAroundPosition(new Vector2(CenterX * 32f, CenterY * 32f), chunkRadius: 1, evictionRadius: 8);
        for (int dy = -5; dy <= 5; dy++)
        {
            for (int dx = -5; dx <= 5; dx++)
            {
                _chunks.LayTile(CenterX + dx, CenterY + dy, new MapTile(BiomeKind.LushPlains, 0.5f, 0.5f, 0.5f, !standable, 0));
            }
        }

        return new VillagerPlacer(_chunks, _actors, 32f);
    }
}

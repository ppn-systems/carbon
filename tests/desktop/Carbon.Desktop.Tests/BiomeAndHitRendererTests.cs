// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.Configuration.Launch;
using Carbon.App.Abstractions.Configuration.Settings;
using Carbon.App.Abstractions.Events;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Atmospherics.Biomes;
using Carbon.App.Rendering.Composition;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the world renderer wires up for hits and biomes: the preset, the targets and the ambient light.</summary>
public sealed class BiomeAndHitRendererTests
{
    private const float Dt = 1f / 60f;

    [Theory]
    [InlineData(GraphicsQuality.High, true)]
    [InlineData(GraphicsQuality.Low, false)]
    public void UpdateImpact_AnothersKill_ShowsUnlessThePresetIsLow(GraphicsQuality quality, bool shown)
    {
        VectorArtLibrary art = VectorArtLibrary.LoadOrDefault(TestMachine.Resources)!;
        using WorldSceneRenderer renderer = Renderer(art);
        renderer.QualityChoice = quality;
        ushort slime = 0;
        for (ushort id = 1; id < 200 && slime == 0; id++)
        {
            slime = art.TryGetMonster(id, out CompiledVectorRig? rig) && rig.Id == "wild_slime" ? id : slime;
        }

        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.RemoteEntities.Returns([new RemoteEntityView(42UL, EntityKind.Monster, "slime", Vector2.Zero, Vector2.Zero, 8f, 0f, 10f, ArchetypeId: slime)]);
        world.Events.When(w => w.DrainStrikeImpactEvents(Arg.Any<List<StrikeImpactEvent>>()))
            .Do(call => call.Arg<List<StrikeImpactEvent>>().Add(new StrikeImpactEvent(2UL, 42UL, Vector2.Zero, 5f, 50f, false, true, false, false)));

        renderer.Clocks.UpdateImpact(world, new RectangleF(-100f, -100f, 200f, 200f), renderer.Feel, Dt);

        renderer.Impact.Stains.Count.Should().Be(shown ? 1 : 0);
        (renderer.FeedbackTracker.LiveParticleCount > 0).Should().Be(shown);
    }

    [Fact]
    public void LandAir_InAshland_TintsTheSceneAmbientAndAnotherWorldForgetsIt()
    {
        ProceduralWorldGenerator generator = new(1337UL);
        BiomeLocator.TryFind(generator, BiomeKind.VolcanicAshland, 0, 0, 4000, out int tx, out int ty).Should().BeTrue();
        ChunkWorld2D chunkWorld = new(generator);
        using WorldSceneRenderer renderer = Renderer(Substitute.For<IVectorArtLibrary>());
        renderer.Sky.Clock.SyncTo(12f);
        renderer.Sky.Update(0f);
        IWorldReadModel world = QuietWorld.For<IWorldReadModel>();
        world.WorldKind.Returns(WorldKind.Overworld);
        world.LocalPlayerInterpolatedPosition.Returns(new Vector2(tx + 0.5f, ty + 0.5f) * chunkWorld.TileSize);

        renderer.Clocks.Air.Advance(world, chunkWorld, renderer.Sky, Dt);

        Vector3 tint = BiomeMoods.At(BiomeMoodGroup.Ashland, 12f, 0f).AmbientTint;
        tint.Should().NotBe(Vector3.One);
        renderer.Sky.Scene.SceneAmbient.Should().Be(renderer.Sky.Scene.Light.Ambient * tint);

        IWorldTerrainView other = Substitute.For<IWorldTerrainView>();
        other.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(7UL)));
        renderer.EnsureWorldBound(other);

        renderer.Sky.Scene.SceneAmbient.Should().Be(renderer.Sky.Scene.Light.Ambient);
    }

    private static WorldSceneRenderer Renderer(IVectorArtLibrary art) =>
        new(Substitute.For<IGraphicsDevice>(), new ViewOptions(), TestMachine.Resources, art);
}

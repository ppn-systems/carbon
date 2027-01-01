// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Minimap.Exploration;
using Carbon.App.Hud.Minimap.WorldMap;
using Carbon.App.Hud.Minimap.WorldMap.Painters;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Testing;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The line under the world map names the land under the cursor in the player's language.</summary>
[Collection("GameText")]
public sealed class WorldMapReadoutTests : IDisposable
{
    private const float TileSize = 32f;
    private const int Width = 1280;
    private const int Height = 720;

    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose() => GameText.Current = _previous;

    [Fact]
    public void CursorReadout_InVietnamese_NamesTheBiomeFromTheLocale()
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory(TestMachine.Resources)!));
        localizer.SetLanguage("vi").Should().BeTrue();
        GameText.Current = localizer;
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(9001UL), TileSize);
        Vector2 origin = new(16f * TileSize, 16f * TileSize);
        chunks.UpdateAroundPosition(origin, chunkRadius: 2, evictionRadius: 4);
        ExploredMap archive = new(string.Empty);
        archive.BindWorld(9001UL, "Aria");
        archive.RecordAroundPlayer(chunks, null, origin, 0f, exploreRadiusChunks: 1);
        IWorldTerrainView world = Substitute.For<IWorldTerrainView>();
        world.ChunkWorld.Returns(chunks);
        WorldMapUiState state = new();
        state.Camera.Place(new Vector2(16f, 16f));
        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        Vector2 mouse = new(layout.MapViewport.X + (layout.MapViewport.Width * 0.5f), layout.MapViewport.Y + (layout.MapViewport.Height * 0.5f));
        using WorldMapModalWidget map = WorldMaps.Widget(Substitute.For<IGraphicsDevice>(), world, new ManualClock());
        map.TryGetTile(mouse, archive.Pins, archive.Way, state, Width, Height, out int tileX, out int tileY).Should().BeTrue();
        archive.Chunks.TryGetBiome(tileX, tileY, out BiomeKind biome).Should().BeTrue();

        string readout = new WorldMapStatusPainter().Readout(world, archive.Chunks, (tileX, tileY), out bool explored);

        explored.Should().BeTrue();
        readout.Should().Contain(GameText.Get(GameText.BiomeKey(biome)));
    }
}

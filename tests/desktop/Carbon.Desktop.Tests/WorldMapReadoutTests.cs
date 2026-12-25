// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Atlases;
using Carbon.Graphics.Fonts.Model;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Device;
using Carbon.Graphics.OpenGL.Textures;
using Carbon.Maps.Biomes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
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

    private readonly GraphicsDevice _device = new(HeadlessGl.Create());
    private readonly ILocalizer _previous = GameText.Current;

    public void Dispose()
    {
        GameText.Current = _previous;
        _device.Dispose();
    }

    [Fact]
    public void CursorReadout_InVietnamese_NamesTheBiomeFromTheLocale()
    {
        Localizer localizer = new(LocaleCatalog.Load(LocaleCatalog.TryFindDirectory()!));
        localizer.SetLanguage("vi").Should().BeTrue();
        GameText.Current = localizer;
        ChunkWorld2D chunks = new(new ProceduralWorldGenerator(9001UL), TileSize);
        Vector2 origin = new(16f * TileSize, 16f * TileSize);
        chunks.UpdateAroundPosition(origin, chunkRadius: 2, evictionRadius: 4);
        ExploredMapArchive archive = new(string.Empty);
        archive.BindWorld(9001UL, "Aria");
        archive.RecordAroundPlayer(chunks, null, origin, 0f, exploreRadiusChunks: 1);
        IWorldTerrainView world = Substitute.For<IWorldTerrainView>();
        world.ChunkWorld.Returns(chunks);
        WorldMapUiState state = new();
        state.CenterOnTile(16f, 16f);
        WorldMapLayout layout = WorldMapLayout.Compute(Width, Height);
        Vector2 mouse = new(layout.MapViewport.X + (layout.MapViewport.Width * 0.5f), layout.MapViewport.Y + (layout.MapViewport.Height * 0.5f));
        WorldMapModalWidget.TryGetTile(mouse, state, Width, Height, out int tileX, out int tileY).Should().BeTrue();
        archive.TryGetExploredBiome(tileX, tileY, out BiomeKind biome).Should().BeTrue();
        using WorldMapModalWidget widget = new(_device);
        _ = widget.HandleInput(mouse, false, false, false, state, archive, world, Width, Height);
        using SpriteBatch sprites = new(_device);
        using Texture2D texture = new(_device.Gl, _device.StateCache, 16, 16);
        BitmapFontAtlas atlas = new(texture);
        atlas.AddGlyph(new FontGlyph('a', new RectangleF(0f, 0f, 8f, 16f), 0f, 0f, 8f));
        using BitmapFont font = new("test", atlas, new FontMetrics(fontSize: 16f, lineHeight: 20f, baseLine: 16f, spaceWidth: 6f));

        using GameFontSet fonts = new(font);
        sprites.Begin();
        widget.DrawText(sprites, fonts, world, archive, state, Width, Height);
        sprites.End();

        object label = typeof(WorldMapModalWidget).GetField("_cursorReadoutLabel", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(widget)!;
        string readout = (string)label.GetType().GetField("_value", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(label)!;
        readout.Should().Contain(GameText.Get(GameText.BiomeKey(biome)));
    }
}

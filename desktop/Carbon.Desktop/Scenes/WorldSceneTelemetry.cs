// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Contracts.Maps.Building;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Windowing.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Building.Structures;
using Carbon.Maps.Data;
using Carbon.Maps.Streaming;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Tracks biome, elevation, structure, chunk transition logging, and character window title updates for
/// <see cref="WorldGameplayScene"/> (SRP / ISP).
/// </summary>
internal sealed class WorldSceneTelemetry
{
    private BiomeKind _lastBiome = (BiomeKind)255;
    private byte _lastHeight = 255;
    private StructureKind _lastStructure = StructureKind.None;
    private (int X, int Y) _lastChunk = (int.MinValue, int.MinValue);
    private WindowTitleKey _lastTitleKey;

    /// <summary>Gives the window the game's name again: no hero is in a world.</summary>
    public void Release(IGameWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        _lastTitleKey = default;
        window.Title = GameText.Get("hud.window.app_title");
    }

    public void Update(
        IGameWindow window,
        IWorldTerrainView terrain,
        ICharacterProfile profile,
        IVectorArtLibrary? art,
        int ptx,
        int pty,
        Action<int, int>? onChunkChanged = null)
    {
        ChunkWorld2D chunkWorld = terrain.ChunkWorld;
        MapTile currentTile = chunkWorld.Ground.PeekTile(ptx, pty);

        if (currentTile.Biome != _lastBiome)
        {
            _lastBiome = currentTile.Biome;
            string biomeDisplayName = GameText.Get(GameText.BiomeKey(currentTile.Biome));
            Console.WriteLine($"[Biome] Entered: {biomeDisplayName,-16} (Speed: {currentTile.MoveSpeedMultiplier * 100:F0}%)");
        }

        if (currentTile.HeightLevel != _lastHeight)
        {
            _lastHeight = currentTile.HeightLevel;
            Console.WriteLine($"[Topography] Elevation level: {_lastHeight}");
        }

        if (chunkWorld.Buildings.TryGetStructure(ptx, pty, out StructureTile currentStructure))
        {
            if (currentStructure.Type != _lastStructure)
            {
                _lastStructure = currentStructure.Type;
                bool isRoofed = chunkWorld.Buildings.Roofs.IsRoofedAt(ptx, pty);
                string structureName = art is not null && art.TryGetStructure((byte)currentStructure.Type, out CompiledStructureArt? structArt)
                    ? structArt.DisplayName
                    : currentStructure.Type.ToString();
                Console.WriteLine($"[Structure] Entered: {structureName} | Roofed: {isRoofed}");
            }
        }
        else if (_lastStructure != StructureKind.None)
        {
            _lastStructure = StructureKind.None;
        }

        WindowTitleKey titleKey = new(profile.ActiveCharacterName);
        if (titleKey != _lastTitleKey)
        {
            _lastTitleKey = titleKey;
            window.Title = string.IsNullOrWhiteSpace(profile.ActiveCharacterName)
                ? GameText.Get("hud.window.app_title")
                : GameText.Format("hud.window.app_title_character", new TextArg("name", profile.ActiveCharacterName));
        }

        int chunkX = Chunk2D.ToChunkCoord(ptx);
        int chunkY = Chunk2D.ToChunkCoord(pty);
        if (chunkX != _lastChunk.X || chunkY != _lastChunk.Y)
        {
            _lastChunk = (chunkX, chunkY);
            Console.WriteLine($"[ChunkStream] Chunk ({chunkX}, {chunkY}) | Active: {chunkWorld.Chunks.ActiveCount} | Pooled: {chunkWorld.Chunks.PooledCount}");
            onChunkChanged?.Invoke(chunkX, chunkY);
        }
    }

    private readonly record struct WindowTitleKey(string? Character);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Diagnostics;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Menu;

/// <summary>Asks the game for the debug facts: the link, the server, the hero's tile, the graphics card and the version.</summary>
internal sealed class DebugFactsSource(ILinkPing link, IWorldTerrainView terrain, PlayTarget target, MenuStage stage)
{
    private readonly string _version = ShortVersion(typeof(DebugFactsSource).Assembly);
    private object? _server;
    private string _address = string.Empty;
    private BiomeKind _biome = (BiomeKind)255;
    private string _biomeKey = string.Empty;

    /// <summary>Gets the facts of the frame <paramref name="sample"/> was taken from.</summary>
    public DebugFacts Take(in DebugSample sample) => new(
        sample.Fps,
        sample.WorstFrameMs,
        link.Ping,
        this.ServerAddress(),
        sample.InWorld && terrain.IsReady ? this.Place() : null,
        sample.DrawCalls,
        sample.Vertices,
        stage.GraphicsChip ?? string.Empty,
        sample.Quality,
        _version);

    private string? ServerAddress()
    {
        if (target.IsOwnWorld)
        {
            return null;
        }

        if (!ReferenceEquals(_server, target.SelectedServer))
        {
            _server = target.SelectedServer;
            _address = string.Create(CultureInfo.InvariantCulture, $"{target.SelectedServer.Host}:{target.SelectedServer.Port}");
        }

        return _address;
    }

    private HeroPlace Place()
    {
        float tile = MathF.Max(1f, terrain.ChunkWorld.TileSize);
        Vector2 at = terrain.LocalPlayerInterpolatedPosition / tile;
        int x = (int)MathF.Floor(at.X);
        int y = (int)MathF.Floor(at.Y);
        BiomeKind biome = terrain.ChunkWorld.Ground.PeekTile(x, y).Biome;
        if (biome != _biome)
        {
            _biome = biome;
            _biomeKey = GameText.BiomeKey(biome);
        }

        return new HeroPlace(x, y, _biomeKey);
    }

    // The build appends the commit after a plus; the panel has no room for it.
    private static string ShortVersion(Assembly assembly)
    {
        string version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;
        int commit = version.IndexOf('+', StringComparison.Ordinal);
        return commit < 0 ? version : version[..commit];
    }
}

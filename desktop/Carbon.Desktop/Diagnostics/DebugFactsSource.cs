// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud.Settings.Diagnostics;
using Carbon.Desktop.Menu;
using Carbon.Maps.Biomes;

namespace Carbon.Desktop.Diagnostics;

/// <summary>Asks the game for the debug facts: the link, the server, the hero's tile, the graphics card and the version.</summary>
internal sealed class DebugFactsSource(MenuFlow flow)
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
        flow.Session.Ping,
        this.ServerAddress(),
        sample.InWorld && flow.Session.IsReady ? this.Place() : null,
        sample.DrawCalls,
        sample.Vertices,
        flow.GraphicsChip ?? string.Empty,
        sample.Quality,
        _version);

    private string? ServerAddress()
    {
        if (flow.Target.IsOwnWorld)
        {
            return null;
        }

        if (!ReferenceEquals(_server, flow.Target.SelectedServer))
        {
            _server = flow.Target.SelectedServer;
            _address = string.Create(CultureInfo.InvariantCulture, $"{flow.Target.SelectedServer.Host}:{flow.Target.SelectedServer.Port}");
        }

        return _address;
    }

    private HeroPlace Place()
    {
        IWorldSession session = flow.Session;
        float tile = MathF.Max(1f, session.ChunkWorld.TileSize);
        Vector2 at = session.LocalPlayerInterpolatedPosition / tile;
        int x = (int)MathF.Floor(at.X);
        int y = (int)MathF.Floor(at.Y);
        BiomeKind biome = session.ChunkWorld.Ground.PeekTile(x, y).Biome;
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

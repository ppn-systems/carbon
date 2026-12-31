// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Common.Toasts;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Hud.Windows.Menus;

namespace Carbon.Desktop.Hud.Composition;

/// <summary>
/// What the HUD knows of the land: the explored map on disk, the villages found in it, the minimap and the world map
/// window that draw it.
/// </summary>
internal sealed class HudMap : IDisposable
{
    private readonly HudSurface _surface;
    private readonly WorldExplorationTracker _exploration;
    private readonly ToastFeedWidget _toasts;

    internal HudMap(HudSurface surface, string mapsDirectory, ToastFeedWidget toasts, IWorldSession session)
    {
        _surface = surface;
        _toasts = toasts;
        _exploration = new WorldExplorationTracker(mapsDirectory);
        this.Villages = new KnownVillages(_exploration.Map);
        this.Minimap = new MinimapRadarWidget(surface.Resources.Device) { Explored = _exploration.Map.Chunks };
        this.WorldMap = new WorldMapModalWidget(surface.Resources.Device, session, session, session.Quests, session.Pose, session.Travel);
        this.Window = new WorldMapWindow(surface, this.WorldMap, _exploration, session, session, session.Parties);
    }

    /// <summary>Gets the villages the player has found.</summary>
    internal KnownVillages Villages { get; }

    /// <summary>Gets the minimap's widget.</summary>
    internal MinimapRadarWidget Minimap { get; }

    /// <summary>Gets the world map's widget.</summary>
    internal WorldMapModalWidget WorldMap { get; }

    /// <summary>Gets the world map window.</summary>
    internal WorldMapWindow Window { get; }

    /// <summary>Gets the exploration: what the minimap reads and what follows a death.</summary>
    internal WorldExplorationTracker Exploration => _exploration;

    /// <summary>Sets where the world is played, so each server and local world keeps its own explored map (ADR-116).</summary>
    public string Place
    {
        set => _exploration.Map.Place = value;
    }

    /// <summary>Marks a terrain chunk for a minimap and explored-map re-bake (from the session's dirty-chunk feed).</summary>
    public void Invalidate(int chunkX, int chunkY)
    {
        this.Minimap.InvalidateChunk(chunkX, chunkY);
        _exploration.Map.Chunks.Invalidate(chunkX, chunkY);
    }

    /// <summary>Updates chunk exploration history, last-death capture, arrival checks and the async disk save.</summary>
    public void Explore(ICharacterProfile profile, IWorldTerrainView terrain, IDeathSession death, float frameDt, int maxChunksToBake = 4) =>
        _exploration.UpdateExploration(profile, terrain, death, _surface.Art, _toasts, frameDt, maxChunksToBake);

    public void Dispose()
    {
        _exploration.Map.TrySave(force: true);
        this.WorldMap.Dispose();
        this.Minimap.Dispose();
    }
}

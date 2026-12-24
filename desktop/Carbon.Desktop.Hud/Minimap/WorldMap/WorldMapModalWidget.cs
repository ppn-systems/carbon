// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Quests;
using Carbon.Desktop.Hud.Quests;
using Carbon.Desktop.Abstractions.World.Parties;
using Carbon.Desktop.Hud.Party;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Desktop.Hud.Bosses;
using Carbon.Desktop.Hud.Treasure;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Maps.Biomes;
using Carbon.Maps.Data;
using Carbon.Maps.Generators;
using Carbon.Maps.Landmarks;
using Carbon.Desktop.Hud.Tooltips;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// Full-size interactive World Map modal displaying all explored terrain chunks, permanent POIs, live AoI actors,
/// last death location, and named player-chosen waypoint pins with directional navigation activation and deletion.
/// </summary>
internal sealed class WorldMapModalWidget : IDisposable
{
    private static readonly ColorRgba s_fogBackground = new(10, 14, 22, 255);
    private static readonly ColorRgba s_chunkGridColor = new(38, 48, 66, 95);
    private static readonly ColorRgba s_playerArrowOutline = new(12, 16, 24, 255);
    private static readonly ColorRgba s_playerArrowFill = new(255, 255, 255, 255);

    // The chunk grid shows only when zoomed in enough to be a useful scale reference.
    private const float ChunkGridMinPixelsPerTile = 2.5f;

    // Fog feathering: bands per explored edge, each a fraction of a chunk wide, fading from this alpha.
    private const int FogBandSteps = 4;
    private const float FogBandFraction = 0.06f;
    private const int FogBandAlpha = 150;

    // Village and shrine names show from this zoom on (about 400 tiles across a 480-pixel map).
    private const float VillageLabelMinPixelsPerTile = 0.6f;

    private static readonly ColorRgba s_scaleBar = new(236, 228, 208, 255);

    private static readonly string[] s_zoneKeys =
    [
        "world_map.zone_heartland",
        "world_map.zone_frontier",
        "world_map.zone_outer_wilds",
        "world_map.zone_endgame",
    ];

    private readonly BalloonLocator _balloon = new();

    private static readonly string[] s_legendKeys =
    [
        "world_map.legend_village",
        "world_map.legend_shrine",
        "world_map.legend_cave_entrance",
        "world_map.legend_cave_exit",
        "world_map.legend_trader",
        "world_map.legend_smith",
        "world_map.legend_player",
        "world_map.legend_monster",
        "world_map.legend_elite",
        "world_map.legend_boss",
        "world_map.death_marker",
        "world_map.legend_airship",
    ];

    private readonly WorldMapAtlasCache _atlasCache;
    private readonly WorldMapInputController _input = new();
    private readonly CachedText _exploredCountText = new();
    private readonly CachedText _scaleBarText = new();
    private readonly CachedText _pinListHeaderText = new();
    private readonly QuestMarkText _questText = new();
    private readonly CachedLabel<(int X, int Y, byte Biome, byte Zone, bool Explored, bool IsProc, int Version)> _cursorReadoutLabel = new();
    private Vector2 _lastMouseCanvas;
    private NineSliceUiSkin? _skin;
    private bool _pointerDown;
    private bool _disposed;

    /// <summary>Gets or sets the party pings marked on the map (ADR-122).</summary>
    public IReadOnlyList<PartyPingView> Pings { get; set; } = [];

    /// <summary>Gets or sets the party whose members are marked (ADR-101).</summary>
    public PartyView? Party { get; set; }

    public WorldMapModalWidget(IGraphicsDevice device) =>
        _atlasCache = new WorldMapAtlasCache(device ?? throw new ArgumentNullException(nameof(device)));

    /// <summary>Gets whether <paramref name="mousePos"/> falls inside the modal window.</summary>
    public static bool ContainsPoint(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        WorldMapLayout.Compute(viewportWidth, viewportHeight).Window.Contains(mousePos);

    /// <summary>Gets whether <paramref name="mousePos"/> hits the modal header close button.</summary>
    public static bool TryHitTestCloseButton(Vector2 mousePos, int viewportWidth, int viewportHeight) =>
        WorldMapLayout.Compute(viewportWidth, viewportHeight).CloseButton.Contains(mousePos);

    /// <summary>Handles mouse wheel over the World Map viewport (zoom) or pin list sidebar (scroll).</summary>
    public static bool HandleScrollWheel(
        int delta,
        Vector2 mousePos,
        WorldMapUiState state,
        ExploredMapArchive archive,
        int viewportWidth,
        int viewportHeight) =>
        WorldMapInputController.HandleScrollWheel(delta, mousePos, state, archive, viewportWidth, viewportHeight);

    /// <summary>
    /// Updates pan dragging and processes left/right clicks across the toolbar, map canvas, inspector, and pin list.
    /// Returns <see langword="false"/> if the modal requested closing (close button or backdrop click).
    /// </summary>
    public bool HandleInput(
        Vector2 mouseCanvas,
        bool leftClickPressed,
        bool leftMouseDown,
        bool rightClickPressed,
        WorldMapUiState state,
        ExploredMapArchive archive,
        IWorldTerrainView world,
        int viewportWidth,
        int viewportHeight)
    {
        _lastMouseCanvas = mouseCanvas;
        return _input.HandleInput(mouseCanvas, leftClickPressed, leftMouseDown, rightClickPressed, state, archive, world, viewportWidth, viewportHeight);
    }

    /// <summary>Gets the tile under <paramref name="canvasPos"/>; false off the map's plot.</summary>
    public static bool TryGetTile(Vector2 canvasPos, WorldMapUiState state, int viewportWidth, int viewportHeight, out int tileX, out int tileY)
    {
        ArgumentNullException.ThrowIfNull(state);
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        (float x, float y) = CreateView(state, in layout.MapViewport).ScreenToTile(canvasPos);
        tileX = (int)MathF.Floor(x);
        tileY = (int)MathF.Floor(y);
        return IsInMapPlot(in layout, canvasPos, 0f);
    }

    /// <summary>Commits edited draft name back to the active pin when typing.</summary>
    public static void SyncDraftNameLive(WorldMapUiState state, ExploredMapArchive archive) =>
        WorldMapInputController.SyncDraftNameLive(state, archive);

    /// <summary>Pass 1: dark backdrop scrim, modal window frame, buttons, explored chunk atlas, and sidebar cards.</summary>
    public void DrawSkin(
        SpriteBatch spriteBatch,
        GeometryBatch geometryBatch,
        Matrix4x4 screenProj,
        NineSliceUiSkin skin,
        IWorldReadModel world,
        ExploredMapArchive archive,
        WorldMapUiState state,
        int viewportWidth,
        int viewportHeight,
        Vector2 mouseCanvas,
        float backdropFade = 1f,
        bool pointerDown = false)
    {
        _lastMouseCanvas = mouseCanvas;
        _skin = skin;
        _pointerDown = pointerDown;
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
        if (!state.HasInitializedView)
        {
            Vector2 pt = world.LocalPlayerInterpolatedPosition / tileSize;
            state.CenterOnTile(pt.X, pt.Y);
        }

        WorldMapView view = CreateView(state, in layout.MapViewport);
        _atlasCache.PrepareAtlas(archive, world.ChunkWorld, in view);

        geometryBatch.Begin(screenProj);
        UiWindowFrame.DrawScrim(geometryBatch, viewportWidth, viewportHeight, backdropFade);
        geometryBatch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        UiWindowFrame.Draw(spriteBatch, skin, in layout.Window, this.ButtonState(in layout.CloseButton));

        // Toolbar buttons
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.BrowseModeButton, state.ArmedPinIcon is null);
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            RectangleF rect = layout.GetPinToolButton(i);
            this.DrawToolbarButtonSkin(spriteBatch, skin, in rect, state.ArmedPinIcon == (MapPinIconKind)i);
        }

        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.CenterButton, active: false);
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.ZoomOutButton, active: false);
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.ZoomInButton, active: false);
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.FilterMonstersButton, state.ShowMonsters);
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.FilterLandmarksButton, state.ShowLandmarks);
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.FilterPinsButton, state.ShowPins);

        // Map viewport & explored chunks
        skin.DrawFill(spriteBatch, in layout.MapViewport, s_fogBackground);
        _atlasCache.DrawExploredTerrain(spriteBatch, world.ChunkWorld, in view);
        skin.DrawFill(spriteBatch, in layout.MapStatusStrip, UiPalette.GlassWindow);
        this.DrawToolbarButtonSkin(spriteBatch, skin, in layout.LegendButton, state.ShowLegend);
        if (state.ShowLegend)
        {
            skin.DrawFill(spriteBatch, in layout.LegendCard, UiPalette.GlassWindow);
            skin.DrawOutline(spriteBatch, in layout.LegendCard, UiPalette.Hairline);
        }

        WorldMapSidebarRenderer.DrawSkin(spriteBatch, skin, archive, state, in layout, mouseCanvas, pointerDown);

        spriteBatch.End();
    }

    /// <summary>Pass 2: chunk grid, discovered POIs, live entities, pins, player arrow, toolbar glyphs, and caret.</summary>
    public void DrawGeometry(
        GeometryBatch batch,
        IWorldReadModel world,
        ExploredMapArchive archive,
        WorldMapUiState state,
        int viewportWidth,
        int viewportHeight,
        float animTime)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapView view = CreateView(state, in layout.MapViewport);
        float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);

        // Toolbar pin glyphs & close X
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            RectangleF rect = layout.GetPinToolButton(i);
            MapPinGlyphs.DrawPin(batch, rect.Center, (MapPinIconKind)i, 6.5f);
        }

        UiWindowFrame.DrawCloseGlyph(batch, in layout.Window);

        // Chunk grid inside MapViewport
        (int minCx, int minCy, int maxCx, int maxCy) = view.VisibleChunks();
        DrawFogEdges(batch, archive, in view, in layout);
        if (view.PixelsPerTile >= ChunkGridMinPixelsPerTile)
        {
            for (int cx = minCx; cx <= maxCx + 1; cx++)
            {
                float sx = view.Project(cx * Chunk2D.Size, 0f).X;
                if (sx >= layout.MapViewport.X && sx <= layout.MapViewport.Right)
                {
                    batch.DrawLine(new Vector2(sx, layout.MapViewport.Y), new Vector2(sx, layout.MapViewport.Bottom - 26f), s_chunkGridColor, 1f);
                }
            }

            for (int cy = minCy; cy <= maxCy + 1; cy++)
            {
                float sy = view.Project(0f, cy * Chunk2D.Size).Y;
                if (sy >= layout.MapViewport.Y && sy <= layout.MapViewport.Bottom - 26f)
                {
                    batch.DrawLine(new Vector2(layout.MapViewport.X, sy), new Vector2(layout.MapViewport.Right, sy), s_chunkGridColor, 1f);
                }
            }
        }

        // Permanent discovered POIs
        if (state.ShowLandmarks)
        {
            IReadOnlyList<MapLandmark> pois = archive.DiscoveredPois;
            for (int i = 0; i < pois.Count; i++)
            {
                MapLandmark poi = pois[i];
                Vector2 p = view.Project(poi.TileX + 0.5f, poi.TileY + 0.5f);
                if (!IsInMapPlot(in layout, p, 8f))
                {
                    continue;
                }

                if (poi.Type == MapLandmarkKind.MountainShrine)
                {
                    MapPinGlyphs.DrawShrineMarker(batch, p, 6f);
                }
                else if (poi.Type == MapLandmarkKind.CaveEntrance)
                {
                    MapPinGlyphs.DrawCaveEntranceMarker(batch, p, 6.2f);
                }
                else if (poi.Type == MapLandmarkKind.CaveExit)
                {
                    MapPinGlyphs.DrawCaveExitMarker(batch, p, 6.2f);
                }
                else
                {
                    MapPinGlyphs.DrawVillageMarker(batch, p, 7f, poi.Type);
                }
            }
        }

        if (state.ShowLandmarks && _balloon.Find(world.ChunkWorld) is (int balloonX, int balloonY))
        {
            Vector2 at = view.Project(balloonX + 0.5f, balloonY + 0.5f);
            if (IsInMapPlot(in layout, at, 10f))
            {
                MapPinGlyphs.DrawAirshipMarker(batch, at, 7f);
            }
        }

        // Live AoI entities
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is Contracts.Entities.EntityKind.LootDrop or Contracts.Entities.EntityKind.Projectile or Contracts.Entities.EntityKind.Pet)
            {
                continue;
            }

            MinimapIconKind kind = MinimapIconCollector.Classify(in r, world);
            bool isLandmarkNpc = kind is MinimapIconKind.Trader or MinimapIconKind.Blacksmith or MinimapIconKind.Npc;
            if (isLandmarkNpc && !state.ShowLandmarks)
            {
                continue;
            }

            if (!isLandmarkNpc && !state.ShowMonsters)
            {
                continue;
            }

            Vector2 p = view.ProjectWorld(r.Position, tileSize);
            if (!IsInMapPlot(in layout, p, 6f))
            {
                continue;
            }

            MapPinGlyphs.DrawActorMarker(batch, kind, p, scale: 1.32f);
        }

        if (world.WorldBoss is { IsOnMap: true } boss)
        {
            Vector2 spot = view.ProjectWorld(boss.Position, tileSize);
            if (IsInMapPlot(in layout, spot, 8f))
            {
                WorldBossMarker.Draw(batch, spot, 7f, 0f);
            }
        }

        if (world.LocalTreasure is { IsHunting: true } hunt)
        {
            RectangleF plot = layout.MapViewport with { Height = layout.MapViewport.Height - 26f };
            TreasureCircle.Draw(batch, view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f), hunt.RadiusTiles * view.PixelsPerTile, in plot);
        }

        for (int i = 0; i < this.Pings.Count; i++)
        {
            Vector2 at = view.Project(this.Pings[i].TileX + 0.5f, this.Pings[i].TileY + 0.5f);
            if (IsInMapPlot(in layout, at, 8f))
            {
                PartyPingMarkers.Draw(batch, at, 8f, this.Pings[i].Kind);
            }
        }

        for (int i = 0; this.Party is { } party && i < party.Members.Count; i++)
        {
            if (PartyMapMarkers.IsOnMap(party, i))
            {
                Vector2 at = view.ProjectWorld(new Vector2(party.Members[i].X, party.Members[i].Y), tileSize);
                if (IsInMapPlot(in layout, at, 8f))
                {
                    PartyMapMarkers.Draw(batch, at, 6f);
                }
            }
        }

        // Death marker & Player pins
        if (state.ShowPins)
        {
            if (archive.LastDeathTile is (float dtx, float dty))
            {
                Vector2 dp = view.Project(dtx, dty);
                if (IsInMapPlot(in layout, dp, 8f))
                {
                    if (archive.IsTrackingDeath)
                    {
                        batch.DrawCircle(dp, 9f, new ColorRgba(248, 82, 82, 220), 14, 1.4f);
                    }

                    MapPinGlyphs.DrawDeathMarker(batch, dp, 5.5f);
                }
            }

            ReadOnlyCollection<MapPinEntry> pins = archive.Pins;
            for (int i = 0; i < pins.Count; i++)
            {
                MapPinEntry pin = pins[i];
                Vector2 pp = view.Project(pin.TileX, pin.TileY);
                if (!IsInMapPlot(in layout, pp, 8f))
                {
                    continue;
                }

                bool isRoute = pin.Id == archive.ActivePinId;
                bool isSel = pin.Id == state.SelectedPinId;
                MapPinGlyphs.DrawPin(batch, pp, pin.Icon, 7.2f, isRoute, isSel);
            }
        }

        if (world is IWorldQuestView quests && quests.TryGetQuestMarker(out QuestMarker quest))
        {
            Vector2 goal = view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f);
            if (quest.Kind == QuestMarkerKind.Area)
            {
                RectangleF plot = layout.MapViewport with { Height = layout.MapViewport.Height - 26f };
                QuestGoalGlyph.DrawArea(batch, goal, QuestMarker.AreaRadiusTiles * view.PixelsPerTile, in plot);
            }

            if (IsInMapPlot(in layout, goal, 8f))
            {
                QuestGoalGlyph.Draw(batch, goal, 8f);
            }
        }

        // Player arrow
        Vector2 playerScreen = view.ProjectWorld(world.LocalPlayerInterpolatedPosition, tileSize);
        if (IsInMapPlot(in layout, playerScreen, 6f))
        {
            (Vector2 tip, Vector2 left, Vector2 right) = MinimapRadarWidget.GetArrow(playerScreen, world.LocalFacingDirection);
            batch.FillTriangle(
                playerScreen + ((tip - playerScreen) * 1.35f),
                playerScreen + ((left - playerScreen) * 1.35f),
                playerScreen + ((right - playerScreen) * 1.35f),
                s_playerArrowOutline);
            batch.FillTriangle(tip, left, right, s_playerArrowFill);
        }

        // Ghost preview when a pin icon is armed and hovering over map
        if (state.ArmedPinIcon is MapPinIconKind armed && IsInMapPlot(in layout, _lastMouseCanvas, 6f))
        {
            batch.DrawCircle(_lastMouseCanvas, 11f, MapPinGlyphs.GetPinColor(armed) with { A = 190 }, 16, 1.3f);
            MapPinGlyphs.DrawPin(batch, _lastMouseCanvas, armed, 6.5f);
        }

        batch.DrawRectangle(in layout.MapViewport, UiPalette.Hairline, 1f);

        if (state.ShowLegend)
        {
            DrawLegendGlyphs(batch, in layout);
        }

        RectangleF scale = ScaleBarRect(in layout, ScaleBarTiles(view.PixelsPerTile) * view.PixelsPerTile);
        batch.FillRectangle(new RectangleF(scale.X - 1f, scale.Y - 1f, scale.Width + 2f, scale.Height + 2f), s_playerArrowOutline);
        batch.FillRectangle(in scale, s_scaleBar);
        batch.FillRectangle(new RectangleF(scale.X - 1f, scale.Y - 5f, 2f, scale.Height + 6f), s_scaleBar);
        batch.FillRectangle(new RectangleF(scale.Right - 1f, scale.Y - 5f, 2f, scale.Height + 6f), s_scaleBar);

        WorldMapSidebarRenderer.DrawGeometry(batch, archive, state, in layout, animTime);
    }

    /// <summary>
    /// Feathers explored terrain into the fog: each side of an explored chunk that borders an unexplored one gets a
    /// soft band of fog colour fading inward, so exploration reads as a misty frontier instead of a hard square grid.
    /// </summary>
    private static void DrawFogEdges(GeometryBatch batch, ExploredMapArchive archive, in WorldMapView view, in WorldMapLayout layout)
    {
        (int minCx, int minCy, int maxCx, int maxCy) = view.VisibleChunks();
        float chunkPx = Chunk2D.Size * view.PixelsPerTile;
        float band = MathF.Max(1f, chunkPx * FogBandFraction);
        RectangleF clip = new(layout.MapViewport.X, layout.MapViewport.Y, layout.MapViewport.Width, layout.MapStatusStrip.Y - layout.MapViewport.Y);
        for (int cy = minCy; cy <= maxCy; cy++)
        {
            for (int cx = minCx; cx <= maxCx; cx++)
            {
                if (!archive.TryGetChunkSnapshot(cx, cy, out _))
                {
                    continue;
                }

                Vector2 origin = view.Project(cx * Chunk2D.Size, cy * Chunk2D.Size);
                bool north = !archive.TryGetChunkSnapshot(cx, cy - 1, out _);
                bool south = !archive.TryGetChunkSnapshot(cx, cy + 1, out _);
                bool west = !archive.TryGetChunkSnapshot(cx - 1, cy, out _);
                bool east = !archive.TryGetChunkSnapshot(cx + 1, cy, out _);
                for (int step = 0; step < FogBandSteps; step++)
                {
                    float inset = step * band;
                    ColorRgba fog = s_fogBackground with { A = (byte)(FogBandAlpha * (FogBandSteps - step) / FogBandSteps) };
                    if (north)
                    {
                        FillClipped(batch, new RectangleF(origin.X, origin.Y + inset, chunkPx, band), in clip, fog);
                    }

                    if (south)
                    {
                        FillClipped(batch, new RectangleF(origin.X, origin.Y + chunkPx - inset - band, chunkPx, band), in clip, fog);
                    }

                    if (west)
                    {
                        FillClipped(batch, new RectangleF(origin.X + inset, origin.Y, band, chunkPx), in clip, fog);
                    }

                    if (east)
                    {
                        FillClipped(batch, new RectangleF(origin.X + chunkPx - inset - band, origin.Y, band, chunkPx), in clip, fog);
                    }
                }
            }
        }
    }

    private static void FillClipped(GeometryBatch batch, RectangleF rect, in RectangleF clip, ColorRgba color)
    {
        float x0 = MathF.Max(rect.X, clip.X);
        float y0 = MathF.Max(rect.Y, clip.Y);
        float x1 = MathF.Min(rect.Right, clip.Right);
        float y1 = MathF.Min(rect.Bottom, clip.Bottom);
        if (x1 > x0 && y1 > y0)
        {
            batch.FillRectangle(new RectangleF(x0, y0, x1 - x0, y1 - y0), color);
        }
    }

    private static void DrawLegendGlyphs(GeometryBatch batch, in WorldMapLayout layout)
    {
        MapPinGlyphs.DrawVillageMarker(batch, layout.GetLegendGlyphCenter(0), 5.5f, MapLandmarkKind.RiverVillage);
        MapPinGlyphs.DrawShrineMarker(batch, layout.GetLegendGlyphCenter(1), 4.6f);
        MapPinGlyphs.DrawCaveEntranceMarker(batch, layout.GetLegendGlyphCenter(2), 4.8f);
        MapPinGlyphs.DrawCaveExitMarker(batch, layout.GetLegendGlyphCenter(3), 4.8f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Trader, layout.GetLegendGlyphCenter(4), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Blacksmith, layout.GetLegendGlyphCenter(5), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Player, layout.GetLegendGlyphCenter(6), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.Monster, layout.GetLegendGlyphCenter(7), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.MonsterElite, layout.GetLegendGlyphCenter(8), 1.32f);
        MapPinGlyphs.DrawActorMarker(batch, MinimapIconKind.MonsterBoss, layout.GetLegendGlyphCenter(9), 1.0f);
        MapPinGlyphs.DrawDeathMarker(batch, layout.GetLegendGlyphCenter(10), 4.5f);
        MapPinGlyphs.DrawAirshipMarker(batch, layout.GetLegendGlyphCenter(11), 4.6f);
    }

    /// <summary>Pass 3: modal title, pin names, biome/coordinate cursor readout, inspector editor, and list rows.</summary>
    public void DrawText(
        SpriteBatch spriteBatch,
        GameFontSet fonts,
        IWorldTerrainView world,
        ExploredMapArchive archive,
        WorldMapUiState state,
        IVectorArtLibrary? art,
        int viewportWidth,
        int viewportHeight)
    {
        BitmapFont font = fonts.Ui;
        BitmapFont displayFont = fonts.Display;
        BitmapFont numericFont = fonts.Numeric;
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapView view = CreateView(state, in layout.MapViewport);
        ColorRgba outline = UiPalette.TextOutline;

        UiWindowFrame.DrawTitle(spriteBatch, font, GameText.Get("world_map.title"), layout.TitleRect.X, layout.Window.Y, layout.TitleRect.Width);

        string exploredText = _exploredCountText.Format("world_map.explored_count", new TextArg("count", archive.ExploredChunkCount));
        spriteBatch.DrawOutlinedString(numericFont, exploredText, new Vector2(layout.StatsRect.X, layout.StatsRect.Y + 2f), UiPalette.TextMuted, outline, 1, UiMetrics.BodyScale);

        this.DrawButtonLabel(spriteBatch, font, GameText.Get("world_map.tool_browse"), in layout.BrowseModeButton);
        this.DrawButtonLabel(spriteBatch, font, GameText.Get("world_map.center"), in layout.CenterButton);
        this.DrawButtonLabel(spriteBatch, font, "-", in layout.ZoomOutButton);
        this.DrawButtonLabel(spriteBatch, font, "+", in layout.ZoomInButton);
        this.DrawButtonLabel(spriteBatch, font, GameText.Get("world_map.filter_monsters"), in layout.FilterMonstersButton);
        this.DrawButtonLabel(spriteBatch, font, GameText.Get("world_map.filter_landmarks"), in layout.FilterLandmarksButton);
        this.DrawButtonLabel(spriteBatch, font, GameText.Get("world_map.filter_pins"), in layout.FilterPinsButton);
        this.DrawButtonLabel(spriteBatch, font, GameText.Get("world_map.legend"), in layout.LegendButton);
        if (state.ShowLegend)
        {
            for (int row = 0; row < WorldMapLayout.LegendRowCount; row++)
            {
                Vector2 glyph = layout.GetLegendGlyphCenter(row);
                spriteBatch.DrawOutlinedString(font, GameText.Get(s_legendKeys[row]), new Vector2(glyph.X + 14f, glyph.Y - 7f), UiPalette.TextPrimary, outline, 1, UiMetrics.CaptionScale);
            }
        }

        if (world.WorldBoss is { IsOnMap: true } boss)
        {
            float tile = MathF.Max(1f, world.ChunkWorld.TileSize);
            Vector2 under = view.Project(boss.Position.X / tile, boss.Position.Y / tile) + new Vector2(0f, 14f);
            if (IsInMapPlot(in layout, under, 4f))
            {
                string label = GameText.Get(boss.NameKey);
                float half = font.MeasureString(label, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, UiMetrics.BodyScale).Width / 2f;
                spriteBatch.DrawOutlinedString(font, label, new Vector2(under.X - half, under.Y), WorldBossMarker.Color, outline, 1, UiMetrics.BodyScale);
            }
        }

        for (int i = 0; i < this.Pings.Count; i++)
        {
            PartyPingView ping = this.Pings[i];
            Vector2 under = view.Project(ping.TileX + 0.5f, ping.TileY + 0.5f) + new Vector2(0f, 12f);
            if (IsInMapPlot(in layout, under, 4f))
            {
                float half = font.MeasureString(ping.SenderName, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, UiMetrics.BodyScale).Width / 2f;
                spriteBatch.DrawOutlinedString(font, ping.SenderName, new Vector2(under.X - half, under.Y), PartyPingMarkers.ColorOf(ping.Kind), outline, 1, UiMetrics.BodyScale);
            }
        }

        if (world is IWorldQuestView quests && quests.TryGetQuestMarker(out QuestMarker quest))
        {
            Vector2 under = view.Project(quest.TileX + 0.5f, quest.TileY + 0.5f) + new Vector2(0f, 12f);
            if (IsInMapPlot(in layout, under, 4f))
            {
                string label = _questText.Describe(in quest);
                float half = font.MeasureString(label, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, UiMetrics.BodyScale).Width / 2f;
                spriteBatch.DrawOutlinedString(font, label, new Vector2(under.X - half, under.Y), QuestGoalGlyph.Color, outline, 1, UiMetrics.BodyScale);
            }
        }

        if (world.LocalTreasure is { IsHunting: true } hunt)
        {
            Vector2 top = view.Project(hunt.CentreX + 0.5f, hunt.CentreY + 0.5f - hunt.RadiusTiles) - new Vector2(0f, 18f);
            if (IsInMapPlot(in layout, top, 4f))
            {
                string label = GameText.Get("treasure.map_label");
                float half = font.MeasureString(label, Carbon.Graphics.Fonts.Layout.TextLayoutOptions.Default, UiMetrics.BodyScale).Width / 2f;
                spriteBatch.DrawOutlinedString(font, label, new Vector2(top.X - half, top.Y), TreasureCircle.Color, outline, 1, UiMetrics.BodyScale);
            }
        }

        // Village names under their markers once zoomed in far enough to read them.
        if (state.ShowLandmarks && view.PixelsPerTile >= VillageLabelMinPixelsPerTile)
        {
            IReadOnlyList<MapLandmark> pois = archive.DiscoveredPois;
            for (int i = 0; i < pois.Count; i++)
            {
                MapLandmark poi = pois[i];
                Vector2 p = view.Project(poi.TileX + 0.5f, poi.TileY + 0.5f);
                if (!IsInMapPlot(in layout, p, 10f))
                {
                    continue;
                }

                RectangleF labelBox = new(p.X - 70f, p.Y + 9f, 140f, 14f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, GameText.Get(LandmarkNameKey(poi.Type)), in labelBox, UiPalette.TextWarm, outline, UiMetrics.CaptionScale);
            }
        }

        // Pin labels drawn over map when zoomed moderately in or selected/active
        if (state.ShowPins)
        {
            ReadOnlyCollection<MapPinEntry> pins = archive.Pins;
            for (int i = 0; i < pins.Count; i++)
            {
                MapPinEntry pin = pins[i];
                if (view.PixelsPerTile < 1.2f && pin.Id != state.SelectedPinId && pin.Id != archive.ActivePinId)
                {
                    continue;
                }

                Vector2 pp = view.Project(pin.TileX, pin.TileY);
                if (!IsInMapPlot(in layout, pp, 10f))
                {
                    continue;
                }

                RectangleF labelBox = new(pp.X - 60f, pp.Y + 9f, 120f, 14f);
                NineSliceUiSkin.DrawCenteredText(spriteBatch, font, pin.Name, in labelBox, UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);
            }
        }

        // Map bottom cursor readout (land/biome name in Display/Cinzel when over explored terrain)
        string cursorInfo = string.Empty;
        BitmapFont cursorFont = font;
        if (IsInMapPlot(in layout, _lastMouseCanvas, 2f))
        {
            (float tx, float ty) = view.ScreenToTile(_lastMouseCanvas);
            int itx = (int)MathF.Floor(tx);
            int ity = (int)MathF.Floor(ty);
            bool exploredBiome = archive.TryGetExploredBiome(itx, ity, out BiomeKind biome);
            bool isProc = world.ChunkWorld.Generator is ProceduralWorldGenerator;
            byte zone = isProc ? Math.Min(world.GetZoneTier(itx, ity), (byte)(s_zoneKeys.Length - 1)) : (byte)0;
            cursorInfo = _cursorReadoutLabel.Get(
                (itx, ity, (byte)biome, zone, exploredBiome, isProc, GameText.Current.Version),
                _ =>
                {
                    string biomeText = exploredBiome
                        ? (art?.GetBiomeDisplayName((byte)biome) ?? biome.ToString())
                        : GameText.Get("world_map.unexplored");
                    return isProc
                        ? GameText.Format(
                            "world_map.cursor_readout_zone",
                            new TextArg("x", itx),
                            new TextArg("y", ity),
                            new TextArg("biome", biomeText),
                            new TextArg("zone", GameText.Get(s_zoneKeys[zone])))
                        : GameText.Format(
                            "world_map.cursor_readout",
                            new TextArg("x", itx),
                            new TextArg("y", ity),
                            new TextArg("biome", biomeText));
                });
            if (exploredBiome)
            {
                cursorFont = displayFont;
            }
        }
        if (cursorInfo.Length > 0)
        {
            NineSliceUiSkin.DrawTruncatedOutlinedString(spriteBatch, cursorFont, cursorInfo, new Vector2(layout.MapStatusStrip.X + 8f, layout.MapStatusStrip.Y + 4f), layout.MapStatusStrip.Width - 16f, UiPalette.TextMuted, outline, UiMetrics.CaptionScale);
        }

        int scaleTiles = ScaleBarTiles(view.PixelsPerTile);
        RectangleF scaleLabel = ScaleBarRect(in layout, scaleTiles * view.PixelsPerTile);
        NineSliceUiSkin.DrawCenteredText(spriteBatch, numericFont, _scaleBarText.Format("world_map.scale_bar", new TextArg("count", scaleTiles)),
            new RectangleF(scaleLabel.X, scaleLabel.Y - 16f, scaleLabel.Width, 14f), UiPalette.TextPrimary, outline, UiMetrics.CaptionScale);

        string? cutName = WorldMapSidebarRenderer.DrawText(spriteBatch, font, numericFont, archive, state, in layout, _lastMouseCanvas, _pinListHeaderText, out RectangleF cutRow);
        if (cutName is not null && _skin is { } skin)
        {
            DrawTooltip(spriteBatch, skin, font, cutName, in cutRow, in layout.Window, viewportWidth, viewportHeight);
        }
    }

    private static void DrawTooltip(
        SpriteBatch spriteBatch,
        NineSliceUiSkin skin,
        BitmapFont font,
        string text,
        in RectangleF anchor,
        in RectangleF window,
        int viewportWidth,
        int viewportHeight)
    {
        TextMeasureOutcome measured = font.MeasureString(text.AsSpan(), TextLayoutOptions.Default, UiMetrics.BodyScale);
        Vector2 size = new(MathF.Ceiling(measured.Width) + 16f, MathF.Ceiling(measured.Height) + 10f);
        RectangleF box = TooltipPlacement.Place(size, in anchor, in window, viewportWidth, viewportHeight);
        skin.DrawFill(spriteBatch, in box, UiPalette.GlassWindow);
        skin.DrawOutline(spriteBatch, in box, UiPalette.Hairline);
        spriteBatch.DrawOutlinedString(font, text, new Vector2(box.X + 8f, box.Y + 5f), UiPalette.TextPrimary, UiPalette.TextOutline, 1, UiMetrics.BodyScale);
    }

    /// <summary>Picks the scale-bar length in tiles: the power of two that draws between 60 and 140 pixels.</summary>
    internal static int ScaleBarTiles(float pixelsPerTile)
    {
        int tiles = 8;
        while (tiles < 4096 && tiles * pixelsPerTile < 60f)
        {
            tiles *= 2;
        }

        return tiles;
    }

    // The scale bar sits in the map's bottom-right corner, just above the status strip.
    private static RectangleF ScaleBarRect(in WorldMapLayout layout, float lengthPx) =>
        new(layout.MapStatusStrip.Right - lengthPx - 10f, layout.MapStatusStrip.Y - 8f, lengthPx, 4f);

    public void Dispose()
    {
        if (!_disposed)
        {
            _atlasCache.Dispose();
            _disposed = true;
        }
    }

    /// <summary>Commits the active draft name to <paramref name="archive"/> or reverts to <see cref="WorldMapUiState.PreEditPinName"/> when cleared empty.</summary>
    public static void CommitOrRevertDraftName(WorldMapUiState state, ExploredMapArchive archive) =>
        WorldMapInputController.CommitOrRevertDraftName(state, archive);

    internal static (int Start, int VisibleCount, int DeathOffset) GetVisiblePinWindow(
        ExploredMapArchive archive,
        WorldMapUiState state,
        in WorldMapLayout layout) =>
        WorldMapSidebarRenderer.GetVisiblePinWindow(archive, state, in layout);

    private static WorldMapView CreateView(WorldMapUiState state, in RectangleF viewport) =>
        new(state.CenterTileX, state.CenterTileY, state.RadiusTiles, viewport);

    internal static bool IsInMapPlot(in WorldMapLayout layout, Vector2 p, float margin) =>
        p.X >= layout.MapViewport.X + margin && p.X <= layout.MapViewport.Right - margin &&
        p.Y >= layout.MapViewport.Y + margin && p.Y <= layout.MapViewport.Bottom - 26f - margin;

    private UiButtonState ButtonState(in RectangleF rect) => UiButton.Resolve(in rect, _lastMouseCanvas, _pointerDown);

    private void DrawToolbarButtonSkin(SpriteBatch spriteBatch, NineSliceUiSkin skin, in RectangleF rect, bool active)
    {
        UiButton.Draw(spriteBatch, skin, in rect, UiButtonKind.Secondary, this.ButtonState(in rect));
        if (active)
        {
            skin.DrawFill(spriteBatch, new RectangleF(rect.X, rect.Bottom - 3f, rect.Width, 3f), UiPalette.Ember);
        }
    }

    private void DrawButtonLabel(SpriteBatch spriteBatch, BitmapFont font, string label, in RectangleF rect) =>
        UiButton.DrawLabel(spriteBatch, font, label, in rect, this.ButtonState(in rect));

    internal static string LandmarkNameKey(PointOfInterestKind type) =>
        LandmarkNameKey(MapLandmarkMapper.FromPointOfInterest(type));

    internal static string LandmarkNameKey(MapLandmarkKind type) => type switch
    {
        MapLandmarkKind.DesertVillage => "world_map.landmark_desert_village",
        MapLandmarkKind.SnowVillage => "world_map.landmark_snow_village",
        MapLandmarkKind.SwampVillage => "world_map.landmark_swamp_village",
        MapLandmarkKind.MountainShrine => "world_map.landmark_shrine",
        MapLandmarkKind.CaveEntrance => "world_map.landmark_cave_entrance",
        MapLandmarkKind.CaveExit => "world_map.landmark_cave_exit",
        MapLandmarkKind.None or MapLandmarkKind.RiverVillage or _ => "world_map.landmark_river_village",
    };

    internal static void DrawCloseCross(GeometryBatch batch, in RectangleF rect, float half = 5f)
    {
        Vector2 c = rect.Center;
        batch.DrawLine(new Vector2(c.X - half, c.Y - half), new Vector2(c.X + half, c.Y + half), UiPalette.TextPrimary, 1.5f);
        batch.DrawLine(new Vector2(c.X + half, c.Y - half), new Vector2(c.X - half, c.Y + half), UiPalette.TextPrimary, 1.5f);
    }
}

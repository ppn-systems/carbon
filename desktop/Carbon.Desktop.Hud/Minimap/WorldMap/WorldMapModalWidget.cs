// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.WorldMap.Marks;
using Carbon.Desktop.Hud.Minimap.WorldMap.Painters;
using Carbon.Desktop.Ui.Controls;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.Ui.Skin.Elements;
using Carbon.Desktop.Ui.Skin.Panels;
using Carbon.Graphics.Batching;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.OpenGL.Abstractions;

namespace Carbon.Desktop.Hud.Minimap.WorldMap;

/// <summary>
/// The World Map window: puts its painters in the order that lets the panels lie over the map, and hands input to its
/// controller.
/// </summary>
internal sealed class WorldMapModalWidget : IDisposable
{
    private readonly WorldMapTerrainPainter _terrain;
    private readonly WorldMapMarkCollector _collector;
    private readonly IWorldTerrainView _land;
    private readonly IQuestSession _quests;
    private readonly MapMarkList _marks = new();
    private readonly WorldMapLabelPainter _labels = new();
    private readonly WorldMapStatusPainter _status = new();
    private readonly WorldMapSidePanelPainter _side = new();
    private readonly WorldMapInputController _input = new();
    private bool _disposed;

    public WorldMapModalWidget(
        IGraphicsDevice device, IWorldTerrainView terrain, INpcCapabilityLookup npcs, IQuestSession quests, IHeroPose pose, ITravelSession travel)
    {
        _terrain = new WorldMapTerrainPainter(device ?? throw new ArgumentNullException(nameof(device)));
        _collector = new WorldMapMarkCollector(terrain, npcs, quests, pose, travel);
        _land = terrain;
        _quests = quests;
    }

    /// <summary>Gets or sets the party pings marked on the map (ADR-122).</summary>
    public IReadOnlyList<PartyPingView> Pings { get; set; } = [];

    /// <summary>Gets or sets the party whose members are marked (ADR-101).</summary>
    public PartyView? Party { get; set; }

    /// <summary>Gets or sets the clock of the delete question.</summary>
    internal TimeProvider Time { get; set; } = TimeProvider.System;

    private double Now => this.Time.GetElapsedTime(0).TotalSeconds;

    /// <summary>Gets the tile under <paramref name="canvasPos"/>; false off the map's plot.</summary>
    public bool TryGetTile(
        Vector2 canvasPos, MapPins pins, WayMarker way, WorldMapUiState state, int viewportWidth, int viewportHeight, out int tileX, out int tileY)
    {
        ArgumentNullException.ThrowIfNull(state);
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, pins, way, state);
        (float x, float y) = state.Camera.View(in layout, this.Now).ScreenToTile(canvasPos);
        tileX = (int)MathF.Floor(x);
        tileY = (int)MathF.Floor(y);
        return WorldMapPlot.For(in layout, in panel, state).Contains(canvasPos, 0f);
    }

    /// <inheritdoc cref="WorldMapInputController.HandleWheel"/>
    public bool HandleWheel(int notches, Vector2 mouse, WorldMapUiState state, MapPins pins, WayMarker way, int viewportWidth, int viewportHeight) =>
        WorldMapInputController.HandleWheel(notches, mouse, state, pins, way, viewportWidth, viewportHeight, this.Now);

    /// <inheritdoc cref="WorldMapInputController.HandleInput"/>
    public bool HandleInput(
        Vector2 mouseCanvas,
        bool leftClickPressed,
        bool leftMouseDown,
        bool rightClickPressed,
        WorldMapUiState state,
        MapPins pins,
        WayMarker way,
        IWorldTerrainView terrain,
        int viewportWidth,
        int viewportHeight) =>
        _input.HandleInput(mouseCanvas, leftClickPressed, leftMouseDown, rightClickPressed, state, pins, way, terrain, viewportWidth, viewportHeight, this.Now);

    public void Render(
        SpriteBatch spriteBatch,
        GeometryBatch batch,
        Matrix4x4 screenProj,
        NineSliceUiSkin skin,
        GameFontSet fonts,
        ExploredChunks chunks,
        MapPins pins,
        WayMarker way,
        WorldMapUiState state,
        int viewportWidth,
        int viewportHeight,
        Vector2 mouse,
        bool pointerDown = false,
        MapLook look = default)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(viewportWidth, viewportHeight);
        state.Camera.Still = look.Still;
        if (!state.Camera.IsPlaced)
        {
            state.Camera.Place(_land.LocalPlayerInterpolatedPosition / MathF.Max(1f, _land.ChunkWorld.TileSize));
        }

        double now = this.Now;
        WorldMapView view = state.Camera.View(in layout, now);
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, pins, way, state);
        WorldMapPlot plot = WorldMapPlot.For(in layout, in panel, state);
        state.OpenedAt ??= look.Seconds;
        float sinceOpened = look.Seconds - state.OpenedAt.Value;
        _collector.Collect(_marks, new MapSources(chunks, pins, way, state, this.Pings, this.Party), in view, in plot);
        _terrain.Prepare(chunks, _land.ChunkWorld, in view);

        // The map and what stands on it.
        batch.Begin(screenProj);
        UiWindowFrame.DrawScrim(batch, viewportWidth, viewportHeight, look.Fade);
        batch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        UiWindowFrame.Draw(spriteBatch, skin, in layout.Window, UiButton.Resolve(in layout.CloseButton, mouse, pointerDown));
        WorldMapToolbar.DrawSkin(spriteBatch, skin, in layout, state, mouse, pointerDown);
        _terrain.DrawSkin(spriteBatch, skin, in layout, in view);
        spriteBatch.End();

        batch.Begin(screenProj);
        UiWindowFrame.DrawCloseGlyph(batch, in layout.Window);
        WorldMapToolbar.DrawGlyphs(batch, in layout);
        WorldMapMarkPainter.DrawAreas(batch, _quests, _land.Treasure, in view, in plot);
        // The ring closes on the hero once the sheet lies open.
        WorldMapMarkPainter.Draw(batch, _marks.Marks, in look, sinceOpened - MapUnfold.Seconds);
        WorldMapGhostPin.Draw(batch, state, in plot, mouse);
        MapRim.Around(batch, in layout.MapViewport);
        batch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        _labels.Draw(spriteBatch, fonts.Ui, _marks.Marks, in plot);
        spriteBatch.End();

        // What lies over the map.
        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        WorldMapUnfoldPainter.Draw(spriteBatch, skin, plot.Area, MapUnfold.Open(sinceOpened, look.Still));
        WorldMapStatusPainter.DrawSkin(spriteBatch, skin, in layout);
        skin.DrawFill(spriteBatch, in layout.LegendButton, UiPalette.CardSolid); // The chip's own glass is lost on snow.
        UiChip.Draw(spriteBatch, skin, in layout.LegendButton, state.ShowLegend, layout.LegendButton.Contains(mouse));
        if (state.ShowLegend)
        {
            WorldMapLegend.DrawSkin(spriteBatch, skin, in layout);
        }

        WorldMapSidePanelPainter.DrawSkin(spriteBatch, skin, pins, way, state, in panel, mouse, pointerDown, now);
        spriteBatch.End();

        batch.Begin(screenProj);
        if (state.ShowLegend)
        {
            WorldMapLegend.DrawGlyphs(batch, in layout);
        }

        WorldMapStatusPainter.DrawGeometry(batch, in layout, in view);
        WorldMapSidePanelPainter.DrawGlyphs(batch, pins, way, in panel);
        batch.End();

        spriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: screenProj);
        UiWindowFrame.DrawTitle(spriteBatch, fonts.Ui, GameText.Get("world_map.title"), layout.Window.X + UiMetrics.WindowInset, layout.Window.Y, layout.Window.Width - 80f);
        WorldMapToolbar.DrawText(spriteBatch, fonts.Ui, in layout, state, mouse, pointerDown);
        UiChip.DrawText(spriteBatch, fonts.Ui, GameText.Get("world_map.legend"), in layout.LegendButton, state.ShowLegend);
        if (state.ShowLegend)
        {
            WorldMapLegend.DrawText(spriteBatch, fonts.Ui, in layout);
        }

        _status.DrawText(spriteBatch, fonts, _land, chunks, state, in layout, in view, in plot, mouse);
        string? cutName = _side.DrawText(spriteBatch, skin, fonts.Ui, pins, way, state, in panel, mouse, pointerDown, now, out RectangleF cutRow);
        if (cutName is not null)
        {
            TextTip.Draw(spriteBatch, skin, fonts.Ui, cutName, in cutRow, viewportWidth, viewportHeight);
        }

        spriteBatch.End();
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _terrain.Dispose();
            _disposed = true;
        }
    }
}

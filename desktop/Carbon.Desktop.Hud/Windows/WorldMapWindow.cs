// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Graphics.Batching;

namespace Carbon.Desktop.Hud.Windows;

/// <summary>The expanded World Map window.</summary>
public sealed class WorldMapWindow : HudWindow
{
    private readonly HudSurface _surface;
    private readonly WorldMapModalWidget _widget;
    private readonly WorldExplorationTracker _exploration;

    internal WorldMapWindow(HudSurface surface, WorldMapModalWidget widget, WorldExplorationTracker exploration)
    {
        _surface = surface;
        _widget = widget;
        _exploration = exploration;
    }

    internal override HudModalKind Kind => HudModalKind.WorldMap;

    internal override void Render(in HudWindowFrame f)
    {
        WorldMapUiState map = _surface.State.WorldMap;
        Vector2 modalMouse = f.Mouse ?? new Vector2(-1f, -1f);
        _widget.DrawSkin(f.SpriteBatch, f.Geometry, f.ScreenProj, f.Skin, f.World, _exploration.Archive, map, f.ViewportWidth, f.ViewportHeight, modalMouse, f.TransitionAlpha, _surface.State.PointerDown);

        f.Geometry.Begin(f.ScreenProj);
        _widget.DrawGeometry(f.Geometry, f.World, _exploration.Archive, map, f.ViewportWidth, f.ViewportHeight, f.AnimTime);
        f.Geometry.End();

        f.SpriteBatch.Begin(DepthSortMode.Immediate, transformMatrix: f.ScreenProj);
        _widget.DrawText(f.SpriteBatch, f.Fonts, f.World, _exploration.Archive, map, f.Art, f.ViewportWidth, f.ViewportHeight);
        f.SpriteBatch.End();
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => WorldMapModalWidget.TryHitTestCloseButton(mouse, width, height);

    internal override bool Contains(Vector2 mouse, int width, int height) => WorldMapModalWidget.ContainsPoint(mouse, width, height);

    /// <summary>Opens the expanded World Map modal centered on the local player.</summary>
    public void OpenWorldMapModal(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _surface.State.CloseAllModals();
        _exploration.Archive.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
        if (world.IsReady)
        {
            _exploration.Archive.RecordAroundPlayer(world.ChunkWorld, _surface.Art, world.LocalPlayerInterpolatedPosition, 0f);
            float tileSize = MathF.Max(1f, world.ChunkWorld.TileSize);
            Vector2 pt = world.LocalPlayerInterpolatedPosition / tileSize;
            _surface.State.WorldMap.CenterOnTile(pt.X, pt.Y);
        }

        _surface.State.ShowWorldMapModal = true;
    }

    /// <summary>Processes mouse clicks and drag-panning inside the World Map modal.</summary>
    public bool HandleWorldMapInput(
        IWorldReadModel world,
        Vector2 mousePos,
        bool leftClickPressed,
        bool leftMouseDown,
        bool rightClickPressed,
        int viewportWidth,
        int viewportHeight)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (!_surface.State.IsVisible || !_surface.State.ShowWorldMapModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        if (!_widget.HandleInput(mousePos, leftClickPressed, leftMouseDown, rightClickPressed, _surface.State.WorldMap, _exploration.Archive, world, viewportWidth, viewportHeight))
        {
            _surface.State.ShowWorldMapModal = false;
            return false;
        }

        return true;
    }

    /// <summary>Gets the tile under the cursor when it is over the open World Map's terrain.</summary>
    public bool TryGetTileAt(Vector2 mousePos, int viewportWidth, int viewportHeight, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (!_surface.State.IsVisible || !_surface.State.ShowWorldMapModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return WorldMapModalWidget.TryGetTile(mousePos, _surface.State.WorldMap, viewportWidth, viewportHeight, out tileX, out tileY);
    }

    /// <summary>Handles scroll-wheel zooming or pin-list scrolling inside the World Map modal.</summary>
    public bool HandleWorldMapScroll(int delta, Vector2 mousePos, int viewportWidth, int viewportHeight)
    {
        if (!_surface.State.IsVisible || !_surface.State.ShowWorldMapModal || viewportWidth <= 0 || viewportHeight <= 0)
        {
            return false;
        }

        (mousePos, viewportWidth, viewportHeight) = _surface.ToCanvas(mousePos, viewportWidth, viewportHeight);
        return WorldMapModalWidget.HandleScrollWheel(delta, mousePos, _surface.State.WorldMap, _exploration.Archive, viewportWidth, viewportHeight);
    }

    /// <summary>Appends a typed character to the World Map pin-name editor.</summary>
    public bool AppendWorldMapPinChar(char ch)
    {
        if (!_surface.State.IsWorldMapInputCapturingText || !_surface.State.WorldMap.AppendChar(ch))
        {
            return false;
        }

        WorldMapModalWidget.SyncDraftNameLive(_surface.State.WorldMap, _exploration.Archive);
        return true;
    }

    /// <summary>Removes one character from the World Map pin-name editor.</summary>
    public bool BackspaceWorldMapPinName()
    {
        if (!_surface.State.IsWorldMapInputCapturingText || !_surface.State.WorldMap.Backspace())
        {
            return false;
        }

        WorldMapModalWidget.SyncDraftNameLive(_surface.State.WorldMap, _exploration.Archive);
        return true;
    }

    /// <summary>Commits the active World Map pin name draft and leaves text focus.</summary>
    public void ConfirmWorldMapPinName()
    {
        WorldMapModalWidget.CommitOrRevertDraftName(_surface.State.WorldMap, _exploration.Archive);
        _surface.State.WorldMap.IsEditingPinName = false;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(width, height);
        targets.Add(layout.BrowseModeButton);
        for (int i = 0; i < 5; i++)
        {
            targets.Add(layout.GetPinToolButton(i));
        }

        targets.Add(layout.CenterButton);
        targets.Add(layout.ZoomOutButton);
        targets.Add(layout.ZoomInButton);
        targets.Add(layout.FilterMonstersButton);
        targets.Add(layout.FilterLandmarksButton);
        targets.Add(layout.FilterPinsButton);
        targets.Add(layout.LegendButton);
        targets.Add(layout.TrackButton);
        targets.Add(layout.DeleteButton);
        targets.Add(layout.CloseButton);
    }
}

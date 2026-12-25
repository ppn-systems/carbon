// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Ui.Controls;
using Carbon.Graphics.Batching.Common;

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
        WorldMapUiState map = surface.State.WorldMap;
        _exploration.Map.Pins.Rebound += map.ForgetChoice;
        map.PinName.Typed += () => WorldMapInputController.SyncDraftNameLive(map, _exploration.Map.Pins);
    }

    internal override HudModalKind Kind => HudModalKind.WorldMap;

    internal override void Render(in HudWindowFrame f)
    {
        _widget.Render(
            f.SpriteBatch, f.Geometry, f.ScreenProj, f.Skin, f.Fonts, f.World, _exploration.Map.Chunks, _exploration.Map.Pins, _exploration.Map.Way, _surface.State.WorldMap,
            f.ViewportWidth, f.ViewportHeight, f.Mouse ?? new Vector2(-1f, -1f), _surface.State.PointerDown,
            new MapLook(f.AnimTime, MapLook.IsStill(_surface.Settings.Display, _surface.QualityInUse), f.TransitionAlpha));
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => WorldMapLayout.Compute(width, height).CloseButton.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => WorldMapLayout.Compute(width, height).Window.Contains(mouse);

    internal override TextFieldBuffer? TextField => _surface.State.WorldMap.PinName;

    internal override bool HandleWheel(in HudPointer p, int notches) =>
        WorldMapModalWidget.HandleWheel(notches, p.Mouse, _surface.State.WorldMap, _exploration.Map.Pins, _exploration.Map.Way, p.ViewportWidth, p.ViewportHeight);

    /// <summary>Opens the expanded World Map modal centered on the local player.</summary>
    public void OpenWorldMapModal(IWorldReadModel world)
    {
        ArgumentNullException.ThrowIfNull(world);
        _surface.State.CloseAllModals();
        _surface.State.WorldMap.ShowLegend = false;
        _surface.State.WorldMap.OpenedAt = null;
        _exploration.Map.BindWorld(world.WorldSeed, world.ActiveCharacterName, world.WorldId);
        if (world.IsReady)
        {
            _exploration.Map.RecordAroundPlayer(world.ChunkWorld, _surface.Art, world.LocalPlayerInterpolatedPosition, 0f);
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
        if (!_widget.HandleInput(mousePos, leftClickPressed, leftMouseDown, rightClickPressed, _surface.State.WorldMap, _exploration.Map.Pins, _exploration.Map.Way, world, viewportWidth, viewportHeight))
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
        return WorldMapModalWidget.TryGetTile(mousePos, _exploration.Map.Pins, _exploration.Map.Way, _surface.State.WorldMap, viewportWidth, viewportHeight, out tileX, out tileY);
    }

    /// <summary>Commits the active World Map pin name draft and leaves text focus.</summary>
    public void ConfirmWorldMapPinName()
    {
        WorldMapInputController.CommitOrRevertDraftName(_surface.State.WorldMap, _exploration.Map.Pins);
        _surface.State.WorldMap.IsEditingPinName = false;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(width, height);
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, _exploration.Map.Pins, _exploration.Map.Way, _surface.State.WorldMap);
        targets.Add(layout.BrowseModeButton);
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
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
        targets.Add(panel.NameField);
        for (int i = 0; i < WorldMapLayout.PinIconCount; i++)
        {
            targets.Add(panel.IconButton(i));
        }

        targets.Add(panel.TrackButton);
        targets.Add(panel.DeleteButton);
        for (int i = panel.List.Range.First; i < panel.List.Range.First + panel.List.Drawn; i++)
        {
            if (panel.List.TryGetRect(i, out RectangleF row))
            {
                targets.Add(row with { Width = row.Width - 32f });
                targets.Add(WorldMapSidePanel.RowDelete(in row));
            }
        }

        targets.Add(layout.CloseButton);
    }
}

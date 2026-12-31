// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Social;
using Carbon.Desktop.Hud.Common;
using Carbon.Desktop.Hud.Common.Frames;
using Carbon.Desktop.Hud.Elements;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.WorldMap;
using Carbon.Desktop.Ui.Controls.Text;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Hud.Windows.Menus;

/// <summary>The expanded World Map window.</summary>
public sealed class WorldMapWindow : HudWindow, IWorldMapOpener
{
    private readonly HudSurface _surface;
    private readonly WorldMapModalWidget _widget;
    private readonly WorldExplorationTracker _exploration;

    private readonly IWorldTerrainView _terrain;
    private readonly ICharacterProfile _profile;
    private readonly IPartySession _parties;

    internal WorldMapWindow(HudSurface surface, WorldMapModalWidget widget, WorldExplorationTracker exploration,
        IWorldTerrainView terrain, ICharacterProfile profile, IPartySession parties)
    {
        _terrain = terrain;
        _profile = profile;
        _parties = parties;
        _surface = surface;
        _widget = widget;
        _exploration = exploration;
        WorldMapUiState map = this.Map;
        _exploration.Map.Pins.Rebound += map.ForgetChoice;
        map.PinName.Typed += () => WorldMapInputController.SyncDraftNameLive(map, _exploration.Map.Pins);
    }

    /// <summary>Gets the camera, pin tool and naming state of the map.</summary>
    public WorldMapUiState Map { get; } = new();

    /// <inheritdoc/>
    public override bool IsCapturingText => this.IsOpen && this.Map.IsEditingPinName;

    internal override void OnClosed() => this.Map.OnClosed();

    internal override void Render(in HudWindowFrame f)
    {
        _widget.Render(
            f.SpriteBatch, f.Geometry, f.ScreenProj, f.Skin, f.Fonts, f.World, _exploration.Map.Chunks, _exploration.Map.Pins, _exploration.Map.Way, this.Map,
            f.ViewportWidth, f.ViewportHeight, f.Mouse ?? new Vector2(-1f, -1f), _surface.State.PointerDown,
            new MapLook(f.AnimTime, MapLook.IsStill(_surface.Settings.Display, _surface.QualityInUse), f.TransitionAlpha));
    }

    internal override bool HitCloseButton(Vector2 mouse, int width, int height) => WorldMapLayout.Compute(width, height).CloseButton.Contains(mouse);

    internal override bool Contains(Vector2 mouse, int width, int height) => WorldMapLayout.Compute(width, height).Window.Contains(mouse);

    internal override TextFieldBuffer? TextField => this.Map.PinName;

    internal override bool HandleWheel(IWorldSession session, in HudWindowInput p, int notches) =>
        _widget.HandleWheel(notches, p.Mouse, this.Map, _exploration.Map.Pins, _exploration.Map.Way, p.ViewportWidth, p.ViewportHeight);

    /// <summary>Enter commits a pin's name, the ping buttons tell the party a tile, and the rest is the map's own.</summary>
    internal override void HandleInput(IWorldSession session, in HudWindowInput input)
    {
        if (this.IsCapturingText && input.Confirm)
        {
            this.ConfirmWorldMapPinName();
        }

        if (input.PingPressed &&
            _widget.TryGetTile(input.Mouse, _exploration.Map.Pins, _exploration.Map.Way, this.Map, input.ViewportWidth, input.ViewportHeight, out int tileX, out int tileY))
        {
            _ = _parties.TryPing(tileX, tileY, input.PingKind);
        }

        if (!_widget.HandleInput(
            input.Mouse, input.LeftPressed, input.LeftHeld, input.RightPressed, this.Map, _exploration.Map.Pins, _exploration.Map.Way, _terrain, input.ViewportWidth,
            input.ViewportHeight))
        {
            this.Registry.Close(this);
        }
    }

    void IWorldMapOpener.CentreOn(Vector2 tile) => this.Map.Camera.Place(tile);

    /// <summary>Opens the expanded World Map modal centered on the local player.</summary>
    public void OpenWorldMapModal()
    {
        this.Registry.CloseAll();
        this.Map.ShowLegend = false;
        this.Map.OpenedAt = null;
        _exploration.Map.BindWorld(_terrain.WorldSeed, _profile.ActiveCharacterName, _terrain.WorldId);
        if (_terrain.IsReady)
        {
            _exploration.Map.RecordAroundPlayer(_terrain.ChunkWorld, _surface.Art, _terrain.LocalPlayerInterpolatedPosition, 0f);
            float tileSize = MathF.Max(1f, _terrain.ChunkWorld.TileSize);
            Vector2 pt = _terrain.LocalPlayerInterpolatedPosition / tileSize;
            this.Map.Camera.Place(pt);
        }

        this.Registry.Open(this);
    }

    /// <summary>Commits the active World Map pin name draft and leaves text focus.</summary>
    public void ConfirmWorldMapPinName()
    {
        WorldMapInputController.CommitOrRevertDraftName(this.Map, _exploration.Map.Pins);
        this.Map.IsEditingPinName = false;
    }

    internal override bool HandleEscape(IWorldSession session)
    {
        if (!this.IsCapturingText)
        {
            return false;
        }

        this.ConfirmWorldMapPinName();
        return true;
    }

    internal override void CollectFocus(HudFocusTargets targets, IWorldSession world, int width, int height)
    {
        WorldMapLayout layout = WorldMapLayout.Compute(width, height);
        WorldMapSidePanel panel = WorldMapSidePanel.For(in layout, _exploration.Map.Pins, _exploration.Map.Way, this.Map);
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

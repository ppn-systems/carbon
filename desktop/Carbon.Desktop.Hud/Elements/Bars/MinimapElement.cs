// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.Abstractions.World.Activities.Runs;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Minimap;
using Carbon.Desktop.Hud.Minimap.Exploration;
using Carbon.Desktop.Hud.Minimap.Markers;
using Carbon.Desktop.Hud.Minimap.Pins;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements.Bars;

/// <summary>The radar minimap (when enabled in the settings) with the navigation banner and overlay.</summary>
public sealed class MinimapElement : HudElementView
{
    private readonly HudSurface _surface;
    private readonly MinimapRadarWidget _minimap;
    private readonly WorldExplorationTracker _exploration;
    private readonly IWorldMapOpener _worldMap;
    private readonly IWorldTerrainView _terrain;
    private readonly IWorldCombatView _combat;
    private readonly INpcCapabilityLookup _npcs;
    private readonly IQuestSession _quests;
    private readonly MinimapNavigationBanner _banner = new();

    internal MinimapElement(HudSurface surface, in MinimapParts parts, IWorldTerrainView terrain, IWorldCombatView combat, INpcCapabilityLookup npcs, IQuestSession quests)
    {
        _surface = surface;
        _minimap = parts.Widget;
        _exploration = parts.Exploration;
        _worldMap = parts.Opener;
        _terrain = terrain;
        _combat = combat;
        _npcs = npcs;
        _quests = quests;
    }

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        MinimapNavigationBanner.DrawSkin(spriteBatch, f.Skin, f.ViewportWidth, _surface.Settings.Display.ShowMinimap, _exploration.Map.Way, _surface.TopStack.SideTop);
        if (_surface.Settings.Display.ShowMinimap)
        {
            _minimap.DrawSkin(spriteBatch, f.Skin, _terrain, f.Art, f.ViewportWidth);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (_surface.Settings.Display.ShowMinimap)
        {
            _minimap.DrawGeometry(f.Geometry, _npcs, _terrain, _combat.Pose, _quests, _combat.LockedTargetNetworkId, f.Art,
                f.ViewportWidth, _exploration.Map.Pins, _exploration.Map.Way,
                    new MapLook(f.AnimTime, MapLook.IsStill(_surface.Settings.Display, _surface.QualityInUse)));
        }

        MinimapNavigationBanner.DrawGeometry(f.Geometry, _terrain, _exploration.Map.Way, f.ViewportWidth, _surface.Settings.Display.ShowMinimap, f.AnimTime, f.PlayerCanvasPos, _surface.TopStack.SideTop);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (_surface.Settings.Display.ShowMinimap)
        {
            _minimap.DrawText(spriteBatch, f.Fonts, f.ViewportWidth);
        }

        _banner.DrawText(spriteBatch, f.Fonts, _terrain, _exploration.Map.Way, f.ViewportWidth, _surface.Settings.Display.ShowMinimap, _surface.TopStack.SideTop);
    }

    internal override PlateKind HitPlate(Vector2 mouse, int windowWidth, int windowHeight)
    {
        if (this.TryHitTestMinimap(mouse, windowWidth))
        {
            return PlateKind.Radar;
        }

        (Vector2 point, int width) = _surface.ToCanvas(mouse, windowWidth);
        bool shown = _surface.Settings.Display.ShowMinimap;
        return _exploration.Map.Way.TryGetTarget(out _) &&
            (MinimapNavigationBanner.GetRect(width, shown, _surface.TopStack.SideTop).Contains(point) ||
             MinimapNavigationBanner.GetCloseRect(width, shown, _surface.TopStack.SideTop).Contains(point))
            ? PlateKind.Plate
            : PlateKind.None;
    }

    /// <summary>Handles clicking the active HUD navigation banner: <c>[X]</c> stops navigation; the banner body centers the World Map on the target.</summary>
    public bool TryHandleMinimapNavigationBannerClick(Vector2 mousePos, int viewportWidth)
    {
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        if (!_surface.State.IsVisible || _surface.State.Windows.HasOpen || !_exploration.Map.Way.TryGetTarget(out MapNavigationTarget target))
        {
            return false;
        }

        if (MinimapNavigationBanner.GetCloseRect(viewportWidth, _surface.Settings.Display.ShowMinimap, _surface.TopStack.SideTop).Contains(mousePos))
        {
            _exploration.Map.Way.Stop();
            return true;
        }

        if (MinimapNavigationBanner.GetRect(viewportWidth, _surface.Settings.Display.ShowMinimap, _surface.TopStack.SideTop).Contains(mousePos))
        {
            _worldMap.OpenWorldMapModal();
            if (target.OtherWorldId is null)
            {
                _worldMap.CentreOn(new Vector2(target.TileX, target.TileY));
            }
            return true;
        }

        return false;
    }

    /// <summary>Returns whether <paramref name="mousePos"/> clicks on the visible radar _minimap.</summary>
    public bool TryHitTestMinimap(Vector2 mousePos, int viewportWidth)
    {
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        return _surface.State.IsVisible && _surface.Settings.Display.ShowMinimap && !_surface.State.Windows.HasOpen && MinimapRadarWidget.ContainsPoint(mousePos, viewportWidth, _minimap.ColumnInset);
    }

    /// <summary>Gets the tile under the cursor when it is over the radar.</summary>
    public bool TryGetMinimapTile(Vector2 mousePos, int viewportWidth, out int tileX, out int tileY)
    {
        tileX = 0;
        tileY = 0;
        if (!this.TryHitTestMinimap(mousePos, viewportWidth))
        {
            return false;
        }

        (mousePos, _) = _surface.ToCanvas(mousePos, viewportWidth);
        (tileX, tileY) = _minimap.TileAt(mousePos);
        return true;
    }

    /// <summary>Zooms the _minimap when the cursor is over it; returns whether the wheel was consumed.</summary>
    /// <param name="mousePos">Cursor position.</param>
    /// <param name="steps">Positive to zoom in.</param>
    /// <param name="viewportWidth">Viewport width.</param>
    public bool TryZoomMinimap(Vector2 mousePos, int steps, int viewportWidth)
    {
        (mousePos, viewportWidth) = _surface.ToCanvas(mousePos, viewportWidth);
        return _surface.State.IsVisible && _surface.Settings.Display.ShowMinimap && !_surface.State.Windows.HasOpen && _minimap.TryZoom(mousePos, steps, viewportWidth);
    }
}

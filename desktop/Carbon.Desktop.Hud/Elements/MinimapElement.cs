// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud.Minimap;
using Carbon.Graphics.Batching.Sprites;

namespace Carbon.Desktop.Hud.Elements;

/// <summary>The radar minimap (when enabled in the settings) with the navigation banner and overlay.</summary>
internal sealed class MinimapElement(HudSurface surface, MinimapRadarWidget minimap, WorldExplorationTracker exploration) : HudElementView
{
    internal override HudElement Element => HudElement.Minimap;

    internal override void DrawSkin(SpriteBatch spriteBatch, in HudFrame f)
    {
        MinimapRadarWidget.DrawNavigationBannerSkin(spriteBatch, f.Skin, f.ViewportWidth, surface.Settings.ShowMinimap, exploration.Archive);
        if (surface.Settings.ShowMinimap)
        {
            minimap.DrawSkin(spriteBatch, f.Skin, f.World, f.Art, f.ViewportWidth);
        }
    }

    internal override void DrawGeometry(in HudFrame f)
    {
        if (surface.Settings.ShowMinimap)
        {
            minimap.DrawGeometry(f.Geometry, f.World, f.World, f.World.LockedTargetNetworkId, f.Art, f.ViewportWidth, exploration.Archive, f.AnimTime);
        }

        MinimapRadarWidget.DrawNavigationOverlayGeometry(f.Geometry, f.World, exploration.Archive, f.ViewportWidth, surface.Settings.ShowMinimap, f.AnimTime, f.PlayerCanvasPos);
    }

    internal override void DrawText(SpriteBatch spriteBatch, in HudFrame f)
    {
        if (surface.Settings.ShowMinimap)
        {
            minimap.DrawText(spriteBatch, f.Fonts, f.World, f.ViewportWidth);
        }

        MinimapRadarWidget.DrawNavigationBannerText(spriteBatch, f.Fonts, f.World, exploration.Archive, f.ViewportWidth, surface.Settings.ShowMinimap);
    }
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click on the navigation banner stops the way or shows its target on the map.</summary>
internal sealed class NavigationBannerPress(IWorldReadModel world, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press) =>
        press.HudShown && hud.Elements.Minimap.TryHandleMinimapNavigationBannerClick(world, press.Input.MouseScreenPosition, press.Width);
}

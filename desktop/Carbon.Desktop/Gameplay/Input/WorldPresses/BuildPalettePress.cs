// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.WorldPresses;

/// <summary>A click on the open build palette is the palette's.</summary>
internal sealed class BuildPalettePress(IWorldConstructionView construction, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press) =>
        press.HudShown && hud.Elements.BuildPalette.TryHandleBuildPaletteClick(construction, press.Input.MouseScreenPosition, press.Width, press.Height);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Gameplay.Input.WorldPresses;
using Carbon.Desktop.Hud.Composition;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click on a status icon opens its details; one outside open details closes them.</summary>
internal sealed class StatusStripPress(IWorldSession session, HudOverlayRenderer hud) : IPressHandler
{
    public bool TryHandle(in WorldPress press) =>
        press.HudShown && hud.Elements.StatusStrip.TryHandleStatusStripClick(session, press.Input.MouseScreenPosition, press.Width);
}

// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Abstractions.Session;
using Carbon.Desktop.Hud;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Whether the pointer is on a widget of the HUD: what is drawn there takes the press, not the world behind it.</summary>
internal sealed class PointerOverHud(IWorldSession session, HudOverlayRenderer hud)
{
    /// <summary>Whether it is on the build palette, the status strip, the hotbar, the skill bar or the radar.</summary>
    public bool IsOver(in WorldPress press) =>
        press.HudShown &&
        (hud.BuildPalette.IsOverBuildPalette(press.Input.MouseScreenPosition, press.Width, press.Height) ||
         hud.StatusStrip.IsOverStatusStrip(session, press.Input.MouseScreenPosition, press.Width) ||
         hud.Hotbar.TryHitTestHotbar(press.Input.MouseScreenPosition, press.Width, press.Height, out _) ||
         hud.SkillBar.TryHitTestSkill(session, press.Input.MouseScreenPosition, press.Width, press.Height, out _) ||
         hud.MinimapPanel.TryHitTestMinimap(press.Input.MouseScreenPosition, press.Width));
}

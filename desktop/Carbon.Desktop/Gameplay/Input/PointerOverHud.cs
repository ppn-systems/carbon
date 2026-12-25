// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Hud;
using Carbon.Desktop.Abstractions.Session;

namespace Carbon.Desktop.Gameplay.Input;

/// <summary>Whether the pointer is on a widget of the HUD that is drawn over the world.</summary>
internal sealed class PointerOverHud(IWorldSession session, HudOverlayRenderer hud)
{
    /// <summary>Whether it is on the build palette, the status strip, the hotbar or the skill bar.</summary>
    public bool IsOverWidgets(in WorldPress press) =>
        press.HudShown &&
        (hud.BuildPalette.IsOverBuildPalette(press.Input.MouseScreenPosition, press.Width, press.Height) ||
         hud.StatusStrip.IsOverStatusStrip(session, press.Input.MouseScreenPosition, press.Width) ||
         this.IsOverHotbar(in press) ||
         hud.SkillBar.TryHitTestSkill(session, press.Input.MouseScreenPosition, press.Width, press.Height, out _));

    /// <summary>Whether it is on the hotbar.</summary>
    public bool IsOverHotbar(in WorldPress press) =>
        press.HudShown && hud.Hotbar.TryHitTestHotbar(press.Input.MouseScreenPosition, press.Width, press.Height, out _);
}

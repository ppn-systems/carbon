// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Hud.Composition;
using Carbon.Desktop.Gameplay.Input.WorldPresses;

namespace Carbon.Desktop.Gameplay.Input.HudPresses;

/// <summary>A click on a skill slot casts its skill at the best target.</summary>
internal sealed class SkillBarPress(IWorldCombatView combat, HudOverlayRenderer hud, SkillCasting skills) : IPressHandler
{
    public bool TryHandle(in WorldPress press)
    {
        if (!press.HudShown ||
            !hud.Elements.SkillBar.TryHitTestSkill(combat, press.Input.MouseScreenPosition, press.Width, press.Height, out ushort skillId))
        {
            return false;
        }

        skills.CastAtBestTarget(skillId);
        return true;
    }
}
